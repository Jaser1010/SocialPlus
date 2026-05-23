using Xunit;

namespace SocialPluse.IntegrationTests
{
	// The string name must match exactly in the [Collection] attributes later
	[CollectionDefinition("Shared API Collection")]
	public class SharedTestCollection : ICollectionFixture<SocialPluseApiFactory>
	{
		// This class has no code, and is never created. Its purpose is simply
		// to be the place to apply [CollectionDefinition] and all the
		// ICollectionFixture<> interfaces.
	}
}