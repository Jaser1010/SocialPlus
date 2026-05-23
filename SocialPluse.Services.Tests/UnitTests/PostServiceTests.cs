using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Moq;
using SocialPluse.Domain.Entities;
using SocialPluse.Services.Abstraction.IRepositories;
using SocialPluse.Services.Abstraction.IService;
using SocialPluse.Services.Services;
using SocialPluse.Shared.DTOs.Posts;

namespace SocialPluse.Services.Tests.UnitTests
{
	public class PostServiceTests
	{
		private readonly Mock<IPostRepository> _mockPostRepo;
		private readonly Mock<IUserRepository> _mockUserRepo;
		private readonly Mock<IBackgroundJobPublisher> _mockJobPublisher;
		private readonly Mock<ILogger<PostService>> _mockLogger;
		private readonly Mock<IDbContextTransaction> _mockTransaction;
		private readonly PostService _sut;

		public PostServiceTests()
		{
			_mockPostRepo = new Mock<IPostRepository>();
			_mockUserRepo = new Mock<IUserRepository>();
			_mockJobPublisher = new Mock<IBackgroundJobPublisher>();
			_mockLogger = new Mock<ILogger<PostService>>();
			_mockTransaction = new Mock<IDbContextTransaction>();

			_mockPostRepo.Setup(r => r.BeginTransactionAsync()).ReturnsAsync(_mockTransaction.Object);

			_sut = new PostService(
				_mockPostRepo.Object,
				_mockUserRepo.Object,
				_mockJobPublisher.Object,
				_mockLogger.Object);
		}

		[Fact]
		public async Task CreatePostAsync_WhenUserDoesNotExist_ShouldThrowKeyNotFound()
		{
			// Arrange
			_mockUserRepo.Setup(r => r.GetUsernameAsync(It.IsAny<Guid>())).ReturnsAsync((string?)null);

			// Act & Assert
			await Assert.ThrowsAsync<KeyNotFoundException>(() =>
				_sut.CreatePostAsync(Guid.NewGuid(), new CreatePostRequest { Text = "Hello" }));
		}

		[Fact]
		public async Task CreatePostAsync_WhenValid_ShouldSaveAndEnqueueFanout()
		{
			// Arrange
			var userId = Guid.NewGuid();
			var request = new CreatePostRequest { Text = "Valid post" };
			_mockUserRepo.Setup(r => r.GetUsernameAsync(userId)).ReturnsAsync("testuser");

			// Act
			var result = await _sut.CreatePostAsync(userId, request);

			// Assert
			Assert.NotNull(result);
			_mockPostRepo.Verify(r => r.AddAsync(It.IsAny<Post>()), Times.Once);
			_mockJobPublisher.Verify(p => p.EnqueuePostFanoutJob(It.IsAny<Guid>(), userId), Times.Once);
			_mockTransaction.Verify(t => t.CommitAsync(default), Times.Once);
		}

		[Fact]
		public async Task DeletePostAsync_WhenNotOwner_ShouldThrowUnauthorized()
		{
			// Arrange
			var postId = Guid.NewGuid();
			var ownerId = Guid.NewGuid();
			var attackerId = Guid.NewGuid();

			_mockPostRepo.Setup(r => r.GetByIdAsync(postId)).ReturnsAsync(new Post { AuthorId = ownerId });

			// Act & Assert
			await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
				_sut.DeletePostAsync(postId, attackerId));

			_mockPostRepo.Verify(r => r.DeleteAsync(It.IsAny<Post>()), Times.Never);
			_mockLogger.Verify(l => l.Log(
				LogLevel.Warning,
				It.IsAny<EventId>(),
				It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Security Alert")),
				null,
				It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
		}

		[Fact]
		public async Task DeletePostAsync_WhenValid_ShouldDeleteAndCommit()
		{
			// Arrange
			var postId = Guid.NewGuid();
			var ownerId = Guid.NewGuid();

			_mockPostRepo.Setup(r => r.GetByIdAsync(postId)).ReturnsAsync(new Post { AuthorId = ownerId });

			// Act
			await _sut.DeletePostAsync(postId, ownerId);

			// Assert
			_mockPostRepo.Verify(r => r.DeleteAsync(It.IsAny<Post>()), Times.Once);
			_mockTransaction.Verify(t => t.CommitAsync(default), Times.Once);
		}
	}
}