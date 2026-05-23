using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace SocialPluse.IntegrationTests.Authentication
{
	public class TestAuthHandler
		: AuthenticationHandler<AuthenticationSchemeOptions>
	{
		public const string TestUserId =
			"00000000-0000-0000-0000-000000000001";

		public TestAuthHandler(
			IOptionsMonitor<AuthenticationSchemeOptions> options,
			ILoggerFactory logger,
			UrlEncoder encoder)
			: base(options, logger, encoder)
		{
		}

		protected override Task<AuthenticateResult> HandleAuthenticateAsync()
		{
			var claims = new[]
			{
				new Claim(ClaimTypes.NameIdentifier, TestUserId),
				new Claim("sub", TestUserId)
			};

			var identity = new ClaimsIdentity(claims, "Test");

			var principal = new ClaimsPrincipal(identity);

			var ticket = new AuthenticationTicket(
				principal,
				"Test");

			return Task.FromResult(
				AuthenticateResult.Success(ticket));
		}
	}
}