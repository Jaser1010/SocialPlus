using System.Text;
using FluentValidation;
using FluentValidation.AspNetCore;
using Hangfire;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.WebUtilities;
using Scalar.AspNetCore;
using Serilog;
using SocialPluse.Persistence;
using SocialPluse.Persistence.BackgroundJobs;
using SocialPluse.Services;
using SocialPluse.Services.Abstraction.IService;
using SocialPluse.Shared.Validators;
using SocialPluse.Web.Extensions;
using SocialPluse.Web.Hubs;
using SocialPluse.Web.Middleware;
using SocialPluse.Web.Security;

namespace SocialPluse
{
	public class Program
	{
		public static async Task Main(string[] args)
		{
			// Bootstrap logger explicitly to catch startup errors
			Log.Logger = new LoggerConfiguration()
				.WriteTo.Console()
				.CreateBootstrapLogger();

			try
			{
				Log.Information("Starting SocialPluse API...");
				var builder = WebApplication.CreateBuilder(args);

				// Managed platforms inject PORT and expect the app to bind it. Honour it unless
				// ASP.NET Core's own port/URL settings are already provided.
				var port = Environment.GetEnvironmentVariable("PORT");
				if (!string.IsNullOrWhiteSpace(port)
					&& string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS"))
					&& string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
				{
					builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
				}

				// Accept `postgres://` / `redis://` URLs from managed platforms and rewrite them
				// into the key=value formats Npgsql and StackExchange.Redis expect.
				NormalizeConnectionStrings(builder);

				// Fail fast with actionable messages when required production secrets are missing.
				ValidateStartupConfiguration(builder);

				// Configure Serilog to read from appsettings.json. Seq is optional: the sink is only
				// attached when a server URL is configured, so production does not depend on Seq.
				builder.Host.UseSerilog((context, services, configuration) =>
				{
					configuration
						.ReadFrom.Configuration(context.Configuration)
						.ReadFrom.Services(services)
						.Enrich.FromLogContext()
						.Enrich.WithMachineName()
						.WriteTo.Console();

					var seqUrl = context.Configuration["Seq:ServerUrl"];
					if (!string.IsNullOrWhiteSpace(seqUrl))
						configuration.WriteTo.Seq(seqUrl);
				});

				// --- 1. Service Registrations ---

				// Updated to pass builder.Environment so tests can intercept Redis/Hangfire!
				builder.Services.AddPersistence(builder.Configuration);
				builder.Services.AddHealthChecks()
					.AddNpgSql(sp => sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")!)
					.AddRedis(sp => sp.GetRequiredService<IConfiguration>().GetConnectionString("Redis")!);
				builder.Services.AddServices();

				builder.Services.AddControllers();
				builder.Services.AddOpenApi();
				builder.Services.AddSignalR();

				builder.Services.AddFluentValidationAutoValidation();
				builder.Services.AddValidatorsFromAssemblyContaining<CreatePostRequestValidator>();

				// Required for building Media URLs in LocalMediaService
				builder.Services.AddHttpContextAccessor();

				builder.Services.AddScoped<INotificationSender, SignalRNotificationSender>();
				builder.Services.AddSingleton<IUserIdProvider, SubClaimUserIdProvider>();

				var allowedOrigins = GetAllowedOrigins(builder.Configuration, builder.Environment.IsDevelopment());
				builder.Services.AddCors(options =>
				{
					options.AddPolicy("AllowFrontend", policy =>
					{
						if (allowedOrigins.Length == 0)
						{
							// No cross-origin clients configured. Same-origin calls do not need CORS.
							policy.AllowAnyHeader().AllowAnyMethod();
							return;
						}

						if (allowedOrigins.Contains("*", StringComparer.Ordinal))
						{
							// "*" cannot be combined with credentials, so echo the caller origin instead.
							policy.SetIsOriginAllowed(_ => true)
								.AllowAnyHeader()
								.AllowAnyMethod()
								.AllowCredentials();
							return;
						}

						policy.WithOrigins(allowedOrigins)
							.AllowAnyHeader()
							.AllowAnyMethod()
							.AllowCredentials();
					});
				});

				// Start the Outbox Engine here!
				builder.Services.AddHostedService<OutboxProcessor>();

				var app = builder.Build();

				// Managed PaaS proxies (Railway, Render, Fly, Azure) are not known at build time,
				// so trust the forwarding headers they set. UseForwardedHeaders must run first.
				var forwardedHeaders = new ForwardedHeadersOptions
				{
					ForwardedHeaders = ForwardedHeaders.XForwardedFor
						| ForwardedHeaders.XForwardedProto
						| ForwardedHeaders.XForwardedHost,
					ForwardLimit = 1
				};
				forwardedHeaders.KnownIPNetworks.Clear();
				forwardedHeaders.KnownProxies.Clear();
				app.UseForwardedHeaders(forwardedHeaders);

				// Enable High-Performance Request Logging
				app.UseSerilogRequestLogging(options =>
				{
					// Don't log health checks or spammy endpoints
					options.GetLevel = (httpContext, elapsed, ex) =>
					{
						if (httpContext.Request.Path.StartsWithSegments("/health"))
							return Serilog.Events.LogEventLevel.Debug;
						return ex != null || httpContext.Response.StatusCode > 499
							? Serilog.Events.LogEventLevel.Error
							: Serilog.Events.LogEventLevel.Information;
					};
				});

				// --- 2. Middleware Pipeline (Order is Critical) ---

				// ABSOLUTE TOP: trust proxy headers, then catch errors from all other middlewares
				app.UseCorrelationId();
				app.UseGlobalExceptionMiddleware();
				app.UseCors("AllowFrontend");
				app.UseStaticFiles();

				if (!app.Environment.IsDevelopment())
					app.UseHttpsRedirection();

				// Health checks — before auth so load balancers can ping without credentials
				app.MapHealthChecks("/health", new HealthCheckOptions
				{
					ResponseWriter = async (context, report) =>
					{
						context.Response.ContentType = "application/json";
						var json = System.Text.Json.JsonSerializer.Serialize(new
						{
							status = report.Status.ToString(),
							checks = report.Entries.Select(e => new
							{
								name = e.Key,
								status = e.Value.Status.ToString(),
								duration = e.Value.Duration.TotalMilliseconds
							})
						});
						await context.Response.WriteAsync(json);
					}
				});

				// Identity must come before Authorization
				app.UseAuthentication();
				app.UseAuthorization();

				// --- 3. Feature Endpoints ---

				// The dashboard is Development-only by default. Enable it in production only when an
				// Admin role exists; access is restricted to authenticated Admins.
				if (app.Configuration.GetValue("Hangfire:DashboardEnabled", app.Environment.IsDevelopment()))
				{
					app.UseHangfireDashboard("/hangfire", new DashboardOptions
					{
						Authorization = new[] { new HangfireDashboardAuthorizationFilter(app.Environment) }
					});
				}

				// Apply pending EF Core migrations on startup. Enabled by default so a fresh deploy
				// boots with a valid schema; set Database:ApplyMigrationsOnStartup=false to opt out
				// (for example when running several replicas or an external migration job).
				if (app.Configuration.GetValue("Database:ApplyMigrationsOnStartup", true))
					await app.ApplyMigrationsAsync();

				// OpenAPI + Scalar UI. Enabled by default so the deployed API is explorable;
				// disable with ApiDocs:Enabled=false if you do not want public docs.
				if (app.Configuration.GetValue("ApiDocs:Enabled", true))
				{
					app.MapOpenApi();
					app.MapScalarApiReference();
				}

				app.MapHub<NotificationHub>("/hubs/notifications");
				app.MapControllers();

				app.Run();
			}
			catch (Exception ex)
			{
				Log.Fatal(ex, "SocialPluse API terminated unexpectedly during startup");
				throw;
			}
			finally
			{
				Log.CloseAndFlush();
			}
		}

		/// <summary>
		/// Accepts connection strings in either key=value form or as postgres://, postgresql://,
		/// redis://, rediss:// URLs (common on Railway/Render/Heroku). URL values are converted
		/// in place via an in-memory configuration override.
		/// </summary>
		private static void NormalizeConnectionStrings(WebApplicationBuilder builder)
		{
			var overrides = new Dictionary<string, string?>();
			var configuration = builder.Configuration;

			var postgres = configuration.GetConnectionString("Postgres");
			var postgresFromEnvironment = false;
			if (string.IsNullOrWhiteSpace(postgres))
			{
				postgres = configuration["DATABASE_URL"];
				postgresFromEnvironment = !string.IsNullOrWhiteSpace(postgres);
			}

			if (!string.IsNullOrWhiteSpace(postgres))
			{
				if (IsPostgresUri(postgres))
					overrides["ConnectionStrings:Postgres"] = ConvertPostgresUri(postgres);
				else if (postgresFromEnvironment)
					overrides["ConnectionStrings:Postgres"] = postgres;
			}

			var redis = configuration.GetConnectionString("Redis");
			var redisFromEnvironment = false;
			if (string.IsNullOrWhiteSpace(redis))
			{
				redis = configuration["REDIS_URL"];
				redisFromEnvironment = !string.IsNullOrWhiteSpace(redis);
			}

			if (!string.IsNullOrWhiteSpace(redis))
			{
				if (IsRedisUri(redis))
					overrides["ConnectionStrings:Redis"] = ConvertRedisUri(redis);
				else if (redisFromEnvironment)
					overrides["ConnectionStrings:Redis"] = redis;
			}

			if (overrides.Count > 0)
				builder.Configuration.AddInMemoryCollection(overrides);
		}

		private static bool IsPostgresUri(string value) =>
			value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
			|| value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase);

		private static bool IsRedisUri(string value) =>
			value.StartsWith("redis://", StringComparison.OrdinalIgnoreCase)
			|| value.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase);

		private static string ConvertPostgresUri(string connectionString)
		{
			var uri = new Uri(connectionString);
			var userInfo = uri.UserInfo.Split(':', 2);
			var result = new StringBuilder();

			result.Append("Host=").Append(uri.Host).Append(';');
			result.Append("Port=").Append(uri.IsDefaultPort ? 5432 : uri.Port).Append(';');

			var database = uri.AbsolutePath.Trim('/');
			if (!string.IsNullOrEmpty(database))
				result.Append("Database=").Append(EscapeConnectionStringValue(Uri.UnescapeDataString(database))).Append(';');

			if (userInfo.Length > 0 && !string.IsNullOrEmpty(userInfo[0]))
				result.Append("Username=").Append(EscapeConnectionStringValue(Uri.UnescapeDataString(userInfo[0]))).Append(';');

			if (userInfo.Length > 1 && !string.IsNullOrEmpty(userInfo[1]))
				result.Append("Password=").Append(EscapeConnectionStringValue(Uri.UnescapeDataString(userInfo[1]))).Append(';');

			foreach (var (key, value) in QueryHelpers.ParseQuery(uri.Query))
			{
				if (key.Equals("sslmode", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(value))
					result.Append("SSL Mode=").Append(value.ToString()).Append(';');
			}

			return result.ToString().TrimEnd(';');
		}

		/// <summary>
		/// Quotes a connection-string value when it contains characters that would otherwise
		/// terminate or break the key=value pair (semicolons, quotes, spaces).
		/// </summary>
		private static string EscapeConnectionStringValue(string value)
		{
			if (value.IndexOfAny(new[] { ';', '\'', ' ', '\t' }) < 0)
				return value;

			return "'" + value.Replace("'", "''") + "'";
		}

		private static string ConvertRedisUri(string connectionString)
		{
			var uri = new Uri(connectionString);
			var result = new StringBuilder();

			result.Append(uri.Host).Append(':').Append(uri.IsDefaultPort ? 6379 : uri.Port);

			var userInfo = uri.UserInfo.Split(':', 2);
			if (userInfo.Length > 1 && !string.IsNullOrEmpty(userInfo[1]))
				result.Append(",password=").Append(Uri.UnescapeDataString(userInfo[1]));

			if (uri.Scheme.Equals("rediss", StringComparison.OrdinalIgnoreCase))
				result.Append(",ssl=true");

			return result.ToString();
		}

		/// <summary>
		/// Rejects missing or placeholder secrets outside Development so a misconfigured deploy
		/// fails at startup with a clear message instead of issuing tokens signed with "CHANGE_ME".
		/// </summary>
		private static void ValidateStartupConfiguration(WebApplicationBuilder builder)
		{
			if (builder.Environment.IsDevelopment())
				return;

			var configuration = builder.Configuration;

			if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("Postgres")))
				throw new InvalidOperationException(
					"ConnectionStrings:Postgres is required in production. Set ConnectionStrings__Postgres.");

			if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("Redis")))
				throw new InvalidOperationException(
					"ConnectionStrings:Redis is required in production. Set ConnectionStrings__Redis.");

			var jwtKey = configuration["Jwt:Key"];
			if (string.IsNullOrWhiteSpace(jwtKey)
				|| jwtKey.Length < 32
				|| jwtKey.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase))
			{
				throw new InvalidOperationException(
					"Jwt:Key must be a secret of at least 32 characters and must not contain the placeholder CHANGE_ME. Set Jwt__Key.");
			}

			if (string.IsNullOrWhiteSpace(configuration["Jwt:Issuer"])
				|| string.IsNullOrWhiteSpace(configuration["Jwt:Audience"]))
			{
				throw new InvalidOperationException(
					"Jwt:Issuer and Jwt:Audience are required in production. Set Jwt__Issuer and Jwt__Audience.");
			}
		}

		/// <summary>
		/// Reads allowed CORS origins from either an array-style config section
		/// (Cors:AllowedOrigins:0, :1, ...) or a comma-separated string. In Development the Vite
		/// dev server is allowed by default so local front-end work continues to function.
		/// </summary>
		private static string[] GetAllowedOrigins(IConfiguration configuration, bool isDevelopment)
		{
			var origins = new List<string>();

			foreach (var child in configuration.GetSection("Cors:AllowedOrigins").GetChildren())
			{
				if (!string.IsNullOrWhiteSpace(child.Value))
					origins.Add(child.Value.Trim());
			}

			var raw = configuration["Cors:AllowedOrigins"];
			if (!string.IsNullOrWhiteSpace(raw))
			{
				origins.AddRange(raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
			}

			if (origins.Count == 0 && isDevelopment)
				origins.Add("http://localhost:5173");

			return origins.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
		}
	}
}

// Required so the WebApplicationFactory can see the Program class in the tests
public partial class Program { }
