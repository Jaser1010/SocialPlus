using Microsoft.Extensions.Logging;
using Moq;
using SocialPluse.Services.Abstraction.IRepositories;
using SocialPluse.Services.Abstraction.IService;
using SocialPluse.Services.Services;
using SocialPluse.Shared.DTOs.Users;

namespace SocialPluse.Services.Tests.UnitTests
{
	public class UserServiceTests
	{
		private readonly Mock<IIdentityWrapper> _mockIdentityWrapper;
		private readonly Mock<IPostRepository> _mockPostRepo;
		private readonly Mock<IFollowRepository> _mockFollowRepo;
		private readonly Mock<IUserRepository> _mockUserRepo;
		private readonly Mock<ILogger<UserService>> _mockLogger;
		private readonly UserService _sut;

		public UserServiceTests()
		{
			_mockIdentityWrapper = new Mock<IIdentityWrapper>();
			_mockPostRepo = new Mock<IPostRepository>();
			_mockFollowRepo = new Mock<IFollowRepository>();
			_mockUserRepo = new Mock<IUserRepository>();
			_mockLogger = new Mock<ILogger<UserService>>();

			_sut = new UserService(
				_mockIdentityWrapper.Object,
				_mockPostRepo.Object,
				_mockFollowRepo.Object,
				_mockUserRepo.Object,
				_mockLogger.Object);
		}

		[Theory]
		[InlineData("", "newPass123!")]
		[InlineData("oldPass123!", "")]
		[InlineData(" ", "   ")]
		[InlineData(null, null)]
		public async Task ChangePasswordAsync_WhenFieldsAreEmpty_ShouldThrowInvalidOperationException(
							string? currentPassword, string? newPassword)
		{
			// Arrange
			var userId = Guid.NewGuid();
			var request = new ChangePasswordRequest
			{
				CurrentPassword = currentPassword!,
				NewPassword = newPassword!
			};

			// Act & Assert
			var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
				_sut.ChangePasswordAsync(userId, request));

			Assert.Equal("Current and new password are required.", exception.Message);

			// Verify Identity system was never touched
			_mockIdentityWrapper.Verify(id => id.ChangePasswordAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
		}

		[Fact]
		public async Task UpdateProfileAsync_WhenValid_ShouldCallIdentityWrapperAndReturnProfile()
		{
			// Arrange
			var userId = Guid.NewGuid();
			var request = new UpdateProfileRequest
			{
				DisplayName = "New Name",
				Bio = "New Bio",
				AvatarUrl = "http://example.com/avatar.png"
			};

			var mockUpdatedUser = new UserDetailsDto
			{
				Id = userId,
				Username = "testuser",
				DisplayName = "New Name",
				Bio = "New Bio"
			};

			_mockIdentityWrapper
				.Setup(id => id.GetUserByIdAsync(userId))
				.ReturnsAsync(mockUpdatedUser);

			_mockPostRepo.Setup(repo => repo.GetPostCountAsync(userId)).ReturnsAsync(5);
			_mockFollowRepo.Setup(repo => repo.GetFollowStatsAsync(userId)).ReturnsAsync((10, 20));

			// Act
			var result = await _sut.UpdateProfileAsync(userId, request);

			// Assert
			Assert.NotNull(result);
			Assert.Equal("New Name", result.DisplayName);
			Assert.Equal(5, result.PostsCount);
			Assert.Equal(10, result.FollowersCount);

			_mockIdentityWrapper.Verify(id => id.UpdateProfileAsync(userId, "New Name", "New Bio", "http://example.com/avatar.png"), Times.Once);
		}
	}
}