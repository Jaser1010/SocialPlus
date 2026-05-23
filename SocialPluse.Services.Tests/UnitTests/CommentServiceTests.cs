using Microsoft.Extensions.Logging;
using Moq;
using SocialPluse.Services.Abstraction.IRepositories;
using SocialPluse.Services.Abstraction.IService;
using SocialPluse.Services.Services;
using SocialPluse.Shared.DTOs.Comments;

namespace SocialPluse.Services.Tests.UnitTests
{
	public class CommentServiceTests
	{
		private readonly Mock<ICommentRepository> _mockRepo;
		private readonly Mock<IUserRepository> _mockUserRepo;
		private readonly Mock<IBackgroundJobPublisher> _mockJobPublisher;
		private readonly Mock<ILogger<CommentService>> _mockLogger;
		private readonly CommentService _sut;

		public CommentServiceTests()
		{
			_mockRepo = new Mock<ICommentRepository>();
			_mockUserRepo = new Mock<IUserRepository>();
			_mockJobPublisher = new Mock<IBackgroundJobPublisher>();
			_mockLogger = new Mock<ILogger<CommentService>>();
			_sut = new CommentService(_mockRepo.Object, _mockUserRepo.Object, _mockJobPublisher.Object, _mockLogger.Object);
		}

		[Fact]
		public async Task CreateCommentAsync_WhenPostMissing_ShouldThrowKeyNotFound()
		{
			_mockRepo.Setup(r => r.GetPostAuthorIdAsync(It.IsAny<Guid>())).ReturnsAsync((Guid?)null);

			await Assert.ThrowsAsync<KeyNotFoundException>(() =>
				_sut.CreateCommentAsync(Guid.NewGuid(), Guid.NewGuid(), new CreateCommentRequest { Text = "Hi" }));
		}
	}
}