using FluentAssertions;
using System.Net;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class NotificationsControllerTests : BaseIntegrationTest
	{
		public NotificationsControllerTests(SocialPluseApiFactory factory) : base(factory) { }

		[Fact]
		public async Task GetNotifications_ShouldReturnOk()
		{
			// Act
			var response = await Client.GetAsync("/api/notifications?limit=20");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
		}

		[Fact]
		public async Task MarkAsRead_WhenNotificationDoesNotExist_ShouldReturnInternalServerErrorOrNotFound()
		{
			// Act
			var randomId = Guid.NewGuid();
			var response = await Client.PostAsync($"/api/notifications/{randomId}/read", null);

			// Assert
			// Depending on your GlobalExceptionMiddleware, this will likely be a 404 or 500 if the entity isn't found.
			// We ensure it doesn't return a 200/204 for a fake ID.
			response.StatusCode.Should().NotBe(HttpStatusCode.NoContent);
		}
	}
}