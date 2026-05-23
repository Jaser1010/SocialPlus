using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Moq;
using SocialPluse.Domain.Entities;
using SocialPluse.Services.Abstraction.IRepositories;
using SocialPluse.Services.Abstraction.IService;
using SocialPluse.Services.Services;

namespace SocialPluse.Services.Tests.UnitTests
{
	public class FollowServiceTests
	{
		private readonly Mock<IFollowRepository> _mockFollowRepo;
		private readonly Mock<IUserRepository> _mockUserRepo;
		private readonly Mock<IBackgroundJobPublisher> _mockJobPublisher;
		private readonly Mock<ILogger<FollowService>> _mockLogger;
		private readonly Mock<IDbContextTransaction> _mockTransaction;
		private readonly FollowService _sut;

		public FollowServiceTests()
		{
			_mockFollowRepo = new Mock<IFollowRepository>();
			_mockUserRepo = new Mock<IUserRepository>();
			_mockJobPublisher = new Mock<IBackgroundJobPublisher>();
			_mockLogger = new Mock<ILogger<FollowService>>();
			_mockTransaction = new Mock<IDbContextTransaction>();

			_mockFollowRepo.Setup(repo => repo.BeginTransactionAsync()).ReturnsAsync(_mockTransaction.Object);

			_sut = new FollowService(_mockFollowRepo.Object, _mockUserRepo.Object, _mockJobPublisher.Object, _mockLogger.Object);
		}

		[Fact]
		public async Task FollowAsync_WhenFollowingSelf_ShouldThrowInvalidOperationException()
		{
			// Arrange
			var userId = Guid.NewGuid();

			// Act & Assert
			var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.FollowAsync(userId, userId));
			Assert.Equal("You cannot follow yourself.", ex.Message);
		}

		[Fact]
		public async Task FollowAsync_WhenTargetUserDoesNotExist_ShouldThrowKeyNotFoundException()
		{
			// Arrange
			var followerId = Guid.NewGuid();
			var followeeId = Guid.NewGuid();

			_mockUserRepo.Setup(repo => repo.UserExistsAsync(followeeId)).ReturnsAsync(false);

			// Act & Assert
			var ex = await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.FollowAsync(followerId, followeeId));
			Assert.Equal("User not found.", ex.Message);
		}

		[Fact]
		public async Task FollowAsync_WhenValid_ShouldSaveAndEnqueueJobs()
		{
			// Arrange
			var followerId = Guid.NewGuid();
			var followeeId = Guid.NewGuid();

			_mockUserRepo.Setup(repo => repo.UserExistsAsync(followeeId)).ReturnsAsync(true);
			_mockFollowRepo.Setup(repo => repo.GetFollowAsync(followerId, followeeId)).ReturnsAsync((Follow?)null);

			// Act
			var result = await _sut.FollowAsync(followerId, followeeId);

			// Assert
			Assert.NotNull(result);
			_mockFollowRepo.Verify(repo => repo.AddAsync(It.IsAny<Follow>()), Times.Once);
			_mockFollowRepo.Verify(repo => repo.SaveChangesAsync(), Times.Once);
			_mockTransaction.Verify(tx => tx.CommitAsync(), Times.Once);

			// Verify both background jobs fired
			_mockJobPublisher.Verify(pub => pub.EnqueueFollowNotificationJob(followeeId, followerId), Times.Once);
			_mockJobPublisher.Verify(pub => pub.EnqueueBackfillFeedJob(followerId, followeeId), Times.Once);
		}
	}
}