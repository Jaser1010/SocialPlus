using FluentAssertions;
using SocialPluse.Shared.DTOs.Users;
using System.Net;
using System.Net.Http.Json;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class UsersControllerTests : BaseIntegrationTest
	{
		public UsersControllerTests(SocialPluseApiFactory factory) : base(factory) { }

		[Fact]
		public async Task GetMe_ShouldReturnCurrentUserData()
		{
			// Act
			var response = await Client.GetAsync("/api/users/me");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
			var userDetails = await response.Content.ReadFromJsonAsync<UserDetailsDto>();
			userDetails.Should().NotBeNull();
		}

		[Fact]
		public async Task UpdateMe_WhenValidPayload_ShouldReturnOk()
		{
			// Arrange
			var request = new UpdateProfileRequest
			{
				DisplayName = "Senior Architect",
				Bio = "Strictly enforcing Clean Architecture boundaries."
			};

			// Act
			var response = await Client.PutAsJsonAsync("/api/users/me", request);

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
		}
	}
}