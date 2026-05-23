using Moq;
using SocialPluse.Services.Abstraction.IRepositories;
using SocialPluse.Services.Services;

namespace SocialPluse.Services.Tests.UnitTests
{
	public class AnalyticsServiceTests
	{
		private readonly Mock<IPostRepository> _mockRepo;
		private readonly AnalyticsService _sut;

		public AnalyticsServiceTests()
		{
			_mockRepo = new Mock<IPostRepository>();
			_sut = new AnalyticsService(_mockRepo.Object);
		}

		[Fact]
		public async Task GetTrendingTopicsAsync_ShouldExtractHashtagsCorrectly()
		{
			// Arrange
			var posts = new List<string> { "I love #coding and #dotnet", "Learning #dotnet is fun" };
			_mockRepo.Setup(r => r.GetRecentPostTextsAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), 3000))
					 .ReturnsAsync(posts);

			// Act
			var result = await _sut.GetTrendingTopicsAsync(Guid.NewGuid());

			// Assert
			Assert.Contains(result, r => r.Hashtag == "#dotnet" && r.Mentions == 2);
			Assert.Contains(result, r => r.Hashtag == "#coding" && r.Mentions == 1);
		}
	}
}