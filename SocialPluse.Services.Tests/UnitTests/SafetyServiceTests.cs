using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Moq;
using SocialPluse.Domain.Entities;
using SocialPluse.Services.Abstraction.IRepositories;
using SocialPluse.Services.Abstraction.IService;
using SocialPluse.Services.Services;
using SocialPluse.Shared.DTOs.Safety;

namespace SocialPluse.Services.Tests.UnitTests
{
	public class SafetyServiceTests
	{
		private readonly Mock<ISafetyRepository> _mockSafetyRepo;
		private readonly Mock<IBackgroundJobPublisher> _mockJobPublisher;
		private readonly Mock<ILogger<SafetyService>> _mockLogger;
		private readonly Mock<IDbContextTransaction> _mockTransaction;
		private readonly SafetyService _sut;

		public SafetyServiceTests()
		{
			_mockSafetyRepo = new Mock<ISafetyRepository>();
			_mockJobPublisher = new Mock<IBackgroundJobPublisher>();
			_mockLogger = new Mock<ILogger<SafetyService>>();
			_mockTransaction = new Mock<IDbContextTransaction>();

			_mockSafetyRepo
				.Setup(repo => repo.BeginTransactionAsync())
				.ReturnsAsync(_mockTransaction.Object);

			_sut = new SafetyService(_mockSafetyRepo.Object, _mockJobPublisher.Object, _mockLogger.Object);
		}

		[Fact]
		public async Task BlockUserAsync_WhenBlockingSelf_ShouldThrowInvalidOperationException()
		{
			// Arrange
			var userId = Guid.NewGuid();

			// Act & Assert
			var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
				_sut.BlockUserAsync(userId, userId));

			Assert.Equal("Cannot block yourself.", exception.Message);
			_mockSafetyRepo.Verify(repo => repo.AddBlockAsync(It.IsAny<Block>()), Times.Never);
		}

		// THE MAGIC OF [Theory]: This runs the test 3 times with different inputs
		[Theory]
		[InlineData("user", "", "Reason cannot be empty.")] // Empty reason
		[InlineData("comment", "Spam", "Invalid TargetType. Must be 'user' or 'post'.")] // Bad target type
		[InlineData("user", "Harassment", "You cannot report yourself.")] // Reporting self (requires TargetId == ReporterId)
		public async Task CreateReportAsync_WhenInputIsInvalid_ShouldThrowInvalidOperationException(
			string targetType, string reason, string expectedMessage)
		{
			// Arrange
			var reporterId = Guid.NewGuid();

			// If we are testing the "reporting yourself" boundary, make the TargetId equal to ReporterId
			var targetId = expectedMessage == "You cannot report yourself." ? reporterId : Guid.NewGuid();

			var request = new CreateReportRequest
			{
				TargetId = targetId,
				TargetType = targetType,
				Reason = reason
			};

			// Act & Assert
			var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
				_sut.CreateReportAsync(reporterId, request));

			Assert.Equal(expectedMessage, exception.Message);
			_mockSafetyRepo.Verify(repo => repo.AddReportAsync(It.IsAny<Report>()), Times.Never);
			_mockTransaction.Verify(tx => tx.CommitAsync(), Times.Never);
		}

		[Fact]
		public async Task CreateReportAsync_WhenValid_ShouldSaveAndEnqueueJob()
		{
			// Arrange
			var reporterId = Guid.NewGuid();
			var targetId = Guid.NewGuid();
			var request = new CreateReportRequest
			{
				TargetId = targetId,
				TargetType = "user",
				Reason = "Spamming the feed"
			};

			// Act
			var result = await _sut.CreateReportAsync(reporterId, request);

			// Assert
			Assert.NotNull(result);
			Assert.Equal("user", result.TargetType);
			Assert.Equal("pending", result.Status);

			_mockSafetyRepo.Verify(repo => repo.AddReportAsync(It.IsAny<Report>()), Times.Once);
			_mockSafetyRepo.Verify(repo => repo.SaveChangesAsync(), Times.Once);
			_mockTransaction.Verify(tx => tx.CommitAsync(), Times.Once);

			// Verify Outbox triggered
			_mockJobPublisher.Verify(pub => pub.EnqueueReportNotificationJob(targetId, reporterId), Times.Once);
		}
	}
}