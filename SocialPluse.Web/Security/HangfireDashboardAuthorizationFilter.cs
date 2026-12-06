using Hangfire;
using Hangfire.Dashboard;
using System.Net;

namespace SocialPluse.Web.Security
{
	/// <summary>
	/// Secures the Hangfire dashboard. In Development it allows only loopback requests so the
	/// dashboard is usable locally without exposing it. Outside Development it requires an
	/// authenticated user in the <c>Admin</c> role.
	/// </summary>
	public sealed class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
	{
		private readonly IWebHostEnvironment _environment;

		public HangfireDashboardAuthorizationFilter(IWebHostEnvironment environment)
		{
			_environment = environment;
		}

		public bool Authorize(DashboardContext context)
		{
			var httpContext = context.GetHttpContext();

			if (_environment.IsDevelopment())
			{
				var remoteIp = httpContext.Connection.RemoteIpAddress;
				return remoteIp is not null && IPAddress.IsLoopback(remoteIp);
			}

			var user = httpContext.User;
			return user?.Identity?.IsAuthenticated == true && user.IsInRole("Admin");
		}
	}
}
