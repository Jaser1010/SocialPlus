using Moq;
using SocialPluse.Services.Abstraction.IRepositories;
using SocialPluse.Services.Abstraction.IService;
using SocialPluse.Services.Services;

namespace SocialPluse.Services.Tests.UnitTests
{
	public class BookmarkServiceTests
	{
		private readonly Mock<IPostRepository> _mockRepo;
		private readonly Mock<IPostEnricher> _mockEnricher;
		private readonly BookmarkService _sut;

		public BookmarkServiceTests()
		{
			_mockRepo = new Mock<IPostRepository>();
			_mockEnricher = new Mock<IPostEnricher>();
			_sut = new BookmarkService(_mockRepo.Object, _mockEnricher.Object);
		}

		[Fact]
		public async Task ToggleBookmarkAsync_WhenAlreadyBookmarked_ShouldReturnTrueAndDoNothing()
		{
			var userId = Guid.NewGuid();
			var postId = Guid.NewGuid();

			_mockRepo.Setup(r => r.BeginTransactionAsync()).ReturnsAsync(new Mock<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction>().Object);
			_mockRepo.Setup(r => r.BookmarkExistsAsync(userId, postId)).ReturnsAsync(true);

			var result = await _sut.ToggleBookmarkAsync(userId, postId, true);

			Assert.True(result);
			_mockRepo.Verify(r => r.AddBookmarkAsync(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never);
		}
	}
}