using Microsoft.EntityFrameworkCore.Storage; 
using Microsoft.Extensions.Logging;
using Moq;
using SocialPluse.Domain.Entities;
using SocialPluse.Services.Abstraction.IRepositories;
using SocialPluse.Services.Abstraction.IService;
using SocialPluse.Services.Services;

namespace SocialPluse.Services.Tests.UnitTests
{
	public class LikeServiceTests
	{
		// 1. Define our Fakes (Mocks)
		private readonly Mock<ILikeRepository> _mockLikeRepo;
		private readonly Mock<IBackgroundJobPublisher> _mockJobPublisher;
		private readonly Mock<ILogger<LikeService>> _mockLogger;
		private readonly Mock<IDbContextTransaction> _mockTransaction; // Added to fake EF transactions

		// 2. Define the System Under Test (SUT)
		private readonly LikeService _sut;

		public LikeServiceTests()
		{
			// Initialize the mocks
			_mockLikeRepo = new Mock<ILikeRepository>();
			_mockJobPublisher = new Mock<IBackgroundJobPublisher>();
			_mockLogger = new Mock<ILogger<LikeService>>();
			_mockTransaction = new Mock<IDbContextTransaction>();

			// By default, make our fake repository return a valid transaction wrapper on happy paths
			_mockLikeRepo
				.Setup(repo => repo.BeginTransactionAsync())
				.ReturnsAsync(_mockTransaction.Object);

			// Inject the fakes into the real service
			_sut = new LikeService(_mockLikeRepo.Object, _mockJobPublisher.Object, _mockLogger.Object);
		}

		// --- TEST 1: Post Does Not Exist ---
		[Fact] 
		public async Task LikePostAsync_WhenPostDoesNotExist_ShouldThrowKeyNotFoundException()
		{
			// Arrange
			var userId = Guid.NewGuid();
			var postId = Guid.NewGuid();

			// We instruct our fake repository to return 'null' when GetPostAuthorIdAsync is called
			_mockLikeRepo
				.Setup(repo => repo.GetPostAuthorIdAsync(postId))
				.ReturnsAsync((Guid?)null);

			// Act & Assert
			var exception = await Assert.ThrowsAsync<KeyNotFoundException>(() =>
				_sut.LikePostAsync(userId, postId));

			// Verify the exception message matches your implementation exactly
			Assert.Equal($"Post with id {postId} not found.", exception.Message);

			// Verify that the database AddAsync was NEVER called, because it failed early
			_mockLikeRepo.Verify(repo => repo.AddAsync(It.IsAny<Like>()), Times.Never);
		}

		// --- TEST 2: Duplicate Like Protection ---
		[Fact]
		public async Task LikePostAsync_WhenUserAlreadyLikedPost_ShouldThrowInvalidOperationException()
		{
			// Arrange
			var userId = Guid.NewGuid();
			var postId = Guid.NewGuid();
			var authorId = Guid.NewGuid(); // Valid post author exists

			// 1. Tell repo the post exists by returning an author ID
			_mockLikeRepo
				.Setup(repo => repo.GetPostAuthorIdAsync(postId))
				.ReturnsAsync(authorId);

			// 2. Tell repo an existing like already structurally exists for this specific combination
			_mockLikeRepo
				.Setup(repo => repo.GetLikeAsync(userId, postId))
				.ReturnsAsync(new Like { UserId = userId, PostId = postId });

			// Act & Assert
			var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
				_sut.LikePostAsync(userId, postId));

			// Verify early execution safety message
			Assert.Equal($"User with id {userId} already liked post with id {postId}.", exception.Message);

			// Verify that no duplicate writes or saves were committed to the underlying persistence layers
			_mockLikeRepo.Verify(repo => repo.AddAsync(It.IsAny<Like>()), Times.Never);
			_mockTransaction.Verify(tx => tx.CommitAsync(), Times.Never);
		}

		// --- TEST 3: Happy Path (Valid Write & Outbox Registration) ---
		[Fact]
		public async Task LikePostAsync_WhenValid_ShouldAddLikeAndEnqueueJob()
		{
			// Arrange
			var userId = Guid.NewGuid();
			var postId = Guid.NewGuid();
			var authorId = Guid.NewGuid(); // Different from userId to ensure notification condition triggers

			// 1. Setup valid post author ownership
			_mockLikeRepo
				.Setup(repo => repo.GetPostAuthorIdAsync(postId))
				.ReturnsAsync(authorId);

			// 2. Return null to prove the user has NOT liked this post yet
			_mockLikeRepo
				.Setup(repo => repo.GetLikeAsync(userId, postId))
				.ReturnsAsync((Like?)null);

			// Act
			var result = await _sut.LikePostAsync(userId, postId);

			// Assert
			Assert.NotNull(result);
			Assert.Equal(userId, result.UserId);
			Assert.Equal(postId, result.PostId);

			// Assert: Verify state mutation interactions processed exactly once inside the pipeline boundaries
			_mockLikeRepo.Verify(repo => repo.AddAsync(It.Is<Like>(l => l.UserId == userId && l.PostId == postId)), Times.Once);
			_mockLikeRepo.Verify(repo => repo.SaveChangesAsync(), Times.Once);
			_mockTransaction.Verify(tx => tx.CommitAsync(), Times.Once);

			// Assert: Prove the background Hangfire Outbox job payload was safely dispatched
			_mockJobPublisher.Verify(pub => pub.EnqueueLikeNotificationJob(authorId, userId, postId), Times.Once);
		}

		// --- TEST 4: Unlike Post Does Not Exist ---
		[Fact]
		public async Task UnlikePostAsync_WhenLikeDoesNotExist_ShouldThrowKeyNotFoundException()
		{
			// Arrange
			var userId = Guid.NewGuid();
			var postId = Guid.NewGuid();

			_mockLikeRepo.Setup(repo => repo.GetLikeAsync(userId, postId)).ReturnsAsync((Like?)null);

			// Act & Assert
			var exception = await Assert.ThrowsAsync<KeyNotFoundException>(() =>
				_sut.UnlikePostAsync(userId, postId));

			Assert.Equal($"Like by user with id {userId} on post with id {postId} not found.", exception.Message);
			_mockLikeRepo.Verify(repo => repo.Remove(It.IsAny<Like>()), Times.Never);
		}

		// --- TEST 5: Unlike Post Happy Path ---
		[Fact]
		public async Task UnlikePostAsync_WhenValid_ShouldRemoveLikeAndSave()
		{
			// Arrange
			var userId = Guid.NewGuid();
			var postId = Guid.NewGuid();
			var existingLike = new Like { UserId = userId, PostId = postId };

			_mockLikeRepo.Setup(repo => repo.GetLikeAsync(userId, postId)).ReturnsAsync(existingLike);

			// Act
			await _sut.UnlikePostAsync(userId, postId);

			// Assert
			_mockLikeRepo.Verify(repo => repo.Remove(existingLike), Times.Once);
			_mockLikeRepo.Verify(repo => repo.SaveChangesAsync(), Times.Once);
		}

	}
}