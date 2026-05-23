using Moq;
using SocialPluse.Services.Abstraction.IRepositories;
using SocialPluse.Services.Abstraction.IService;
using SocialPluse.Services.Services;

namespace SocialPluse.Services.Tests.UnitTests
{
	public class FeedServiceTests
	{
		private readonly Mock<IPostRepository> _mockRepo;
		private readonly Mock<IFeedCacheService> _mockCache;
		private readonly Mock<IPostEnricher> _mockEnricher;
		private readonly FeedService _sut;

		public FeedServiceTests()
		{
			_mockRepo = new Mock<IPostRepository>();
			_mockCache = new Mock<IFeedCacheService>();
			_mockEnricher = new Mock<IPostEnricher>();
			_sut = new FeedService(_mockRepo.Object, _mockCache.Object, _mockEnricher.Object);
		}

		[Fact]
		public async Task GetFeedFromCacheAsync_WhenCacheEmpty_CallsDatabaseFeed()
		{
			// Arrange
			var userId = Guid.NewGuid();
			var limit = 10;

			// 1. Setup cache to return empty
			_mockCache.Setup(c => c.GetCachedFeedAsync(userId, null, limit))
					  .ReturnsAsync((new List<Guid>(), null));

			// 2. IMPORTANT: Setup repository to return an empty list instead of null!
			_mockRepo.Setup(r => r.GetFeedPostsAsync(userId, null, limit))
					 .ReturnsAsync(new List<Domain.Entities.Post>()); // Return an empty list, not null

			// Act
			await _sut.GetFeedFromCacheAsync(userId, null, limit);

			// Assert
			_mockRepo.Verify(r => r.GetFeedPostsAsync(userId, null, limit), Times.Once);
		}
	}
}