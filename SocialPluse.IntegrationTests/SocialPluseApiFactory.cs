using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration; // Required for configuration override
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SocialPluse.Persistence.DbContexts;
using SocialPluse.Persistence.IdentityData.Entities;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using SocialPluse.IntegrationTests.Authentication;

namespace SocialPluse.IntegrationTests
{
	public class SocialPluseApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
	{
		private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder("postgres:16-alpine")
			.WithDatabase("socialpulse_test")
			.WithUsername("testuser")
			.WithPassword("testpass")
			.Build();

		private readonly RedisContainer _redisContainer = new RedisBuilder("redis:7-alpine")
			.Build();

		public async Task InitializeAsync()
		{
			await Task.WhenAll(_dbContainer.StartAsync(), _redisContainer.StartAsync());

			// Calling 'Services' triggers the Host to build. Because we injected the config below, 
			// Program.cs will boot up smoothly using the Docker containers!
			using var scope = Services.CreateScope();
			var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
			await context.Database.MigrateAsync();

			if (!context.Users.Any(u => u.Id == Guid.Parse(TestAuthHandler.TestUserId)))
			{
				context.Users.Add(new AppUser
				{
					Id = Guid.Parse(TestAuthHandler.TestUserId),
					UserName = "testuser",
					NormalizedUserName = "TESTUSER", // Required by Identity validation
					Email = "test@socialpulse.com",
					NormalizedEmail = "TEST@SOCIALPULSE.COM", // Required by Identity validation
					SecurityStamp = Guid.NewGuid().ToString(), // CRITICAL: Required for UpdateAsync
					ConcurrencyStamp = Guid.NewGuid().ToString() // CRITICAL: Required for UpdateAsync
				});

				await context.SaveChangesAsync();
			}
		}

		protected override void ConfigureWebHost(IWebHostBuilder builder)
		{
			// --- THE MASTER STROKE ---
			// We dynamically replace the connection strings in the configuration.
			// When DependencyInjection.cs calls config.GetConnectionString("Redis"), 
			// it will pull these Testcontainer strings instead of appsettings.json!
			builder.ConfigureAppConfiguration((context, configBuilder) =>
			{
				configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
				{
					{ "ConnectionStrings:Postgres", _dbContainer.GetConnectionString() },
					{ "ConnectionStrings:Redis", _redisContainer.GetConnectionString() }
				});
			});

			builder.ConfigureTestServices(services =>
			{
				// 1. Bypass Auth
				services.AddAuthentication(options => {
					options.DefaultAuthenticateScheme = "Test";
					options.DefaultChallengeScheme = "Test";
				}).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", options => { });

				// Notice we NO LONGER need to override DbContext, RedisCache, or ConnectionMultiplexer here!
				// Because we fixed the configuration above, the production registrations work perfectly.

				// 2. STRIP OUT AUTOMATIC BACKGROUND RUNNERS
				var outboxHostedService = services.SingleOrDefault(d => d.ImplementationType == typeof(SocialPluse.Persistence.BackgroundJobs.OutboxProcessor));
				if (outboxHostedService != null) services.Remove(outboxHostedService);

				var hangfireHostedService = services.SingleOrDefault(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType?.Name == "BackgroundJobServerHostedService");
				if (hangfireHostedService != null) services.Remove(hangfireHostedService);
			});

			builder.ConfigureLogging(logging => {
				logging.AddConsole();
				logging.SetMinimumLevel(LogLevel.Debug);
			});
		}

		public new async Task DisposeAsync()
		{
			await Task.WhenAll(_dbContainer.DisposeAsync().AsTask(), _redisContainer.DisposeAsync().AsTask());
		}
	}
}