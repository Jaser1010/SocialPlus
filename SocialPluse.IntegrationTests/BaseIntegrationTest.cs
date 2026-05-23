using System.Net.Http.Headers;
using Xunit;

namespace SocialPluse.IntegrationTests
{
	// 1. We remove IClassFixture<SocialPluseApiFactory>
	// 2. We add the Collection attribute linking it to the shared infrastructure
	[Collection("Shared API Collection")]
	public abstract class BaseIntegrationTest
	{
		protected readonly HttpClient Client;

		protected BaseIntegrationTest(SocialPluseApiFactory factory)
		{
			Client = factory.CreateClient();

			Client.DefaultRequestHeaders.Authorization =
					new AuthenticationHeaderValue("Test");
		}
	}
}