using FluentAssertions;
using System.Net;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class FeedsControllerTests : BaseIntegrationTest
	{
		public FeedsControllerTests(SocialPluseApiFactory factory) : base(factory) { }

		[Fact]
		public async Task GetFeed_WhenCalled_ShouldReturnOk()
		{
			// Act
			var response = await Client.GetAsync("/api/feed?limit=20");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
		}
	}
}