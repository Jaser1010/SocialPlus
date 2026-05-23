using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SocialPluse.Persistence.IdentityData.Entities;
using SocialPluse.Shared.DTOs.Auth;
using System.Net;
using System.Net.Http.Json;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class AuthControllerTests : BaseIntegrationTest
	{
		private readonly IServiceProvider _services;
		private readonly HttpClient _unauthenticatedClient;

		public AuthControllerTests(SocialPluseApiFactory factory) : base(factory)
		{
			_services = factory.Services;
			// A clean client that bypasses the BaseIntegrationTest's default Auth header
			_unauthenticatedClient = factory.CreateClient();
		}

		[Fact]
		public async Task Register_WhenValidPayload_ShouldReturnAuthResponse_WithRealJwt()
		{
			// Arrange
			// Take only the first 8 characters of the GUID to stay under the 20-character limit
			var uniqueId = Guid.NewGuid().ToString("N").Substring(0, 8);

			var request = new RegisterRequest
			{
				Username = $"usr_{uniqueId}", // "usr_" (4) + 8 = 12 characters. Perfect.
				Email = $"{uniqueId}@test.com",
				Password = "StrongPassword123!"
			};

			// Act - Using the unauthenticated client
			var response = await _unauthenticatedClient.PostAsJsonAsync("/api/auth/register", request);

			// Assert
			var responseContent = await response.Content.ReadAsStringAsync();

			response.IsSuccessStatusCode.Should().BeTrue(
				$"because the API should accept the registration, but it returned: {responseContent}");

			var authResponse = await response.Content.ReadFromJsonAsync<AuthResponse>();
			authResponse.Should().NotBeNull();
			authResponse!.AccessToken.Should().NotBeNullOrEmpty();
		}

		[Fact]
		public async Task Login_WhenCredentialsValid_ShouldReturnOk()
		{
			// Arrange - The SENIOR way: Seed the user directly via Identity UserManager
			var uniqueId = Guid.NewGuid().ToString("N");
			var email = $"login_{uniqueId}@test.com";
			var password = "StrongPassword123!";

			using (var scope = _services.CreateScope())
			{
				var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
				var user = new AppUser { UserName = $"login_{uniqueId}", Email = email };
				await userManager.CreateAsync(user, password);
			}

			var loginReq = new LoginRequest { Email = email, Password = password };

			// Act
			var response = await _unauthenticatedClient.PostAsJsonAsync("/api/auth/login", loginReq);

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
		}
	}
}