using FluentAssertions;
using System.Net;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class AnalyticsControllerTests : BaseIntegrationTest
	{
		public AnalyticsControllerTests(SocialPluseApiFactory factory) : base(factory) { }

		[Fact]
		public async Task GetMyAnalytics_ShouldReturnOk()
		{
			// Act
			var response = await Client.GetAsync("/api/analytics/me");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
		}

		[Fact]
		public async Task GetTrendingTopics_ShouldReturnOk()
		{
			// Act
			var response = await Client.GetAsync("/api/analytics/trending?limit=5");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
		}
	}
}