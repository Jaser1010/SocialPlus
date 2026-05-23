using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using SocialPluse.Persistence.IdentityData.Entities;
using SocialPluse.Services.Services;
using SocialPluse.Shared.DTOs.Auth;

namespace SocialPluse.Services.Tests.UnitTests
{
	public class AuthServiceTests
	{
		private readonly Mock<UserManager<AppUser>> _mockUserManager;
		private readonly Mock<IConfiguration> _mockConfig;
		private readonly Mock<ILogger<AuthService>> _mockLogger;
		private readonly AuthService _sut;

		public AuthServiceTests()
		{
			// UserManager requires a mock UserStore to initialize properly
			var mockUserStore = new Mock<IUserStore<AppUser>>();
			_mockUserManager = new Mock<UserManager<AppUser>>(mockUserStore.Object, null!, null!, null!, null!, null!, null!, null!, null!);

			_mockConfig = new Mock<IConfiguration>();
			_mockLogger = new Mock<ILogger<AuthService>>();

			_sut = new AuthService(_mockUserManager.Object, _mockConfig.Object, _mockLogger.Object);
		}

		[Fact]
		public async Task LoginAsync_WhenUserNotFound_ShouldThrowUnauthorized()
		{
			// Arrange
			var request = new LoginRequest { Email = "test@test.com", Password = "Password123!" };
			_mockUserManager.Setup(um => um.FindByEmailAsync(request.Email)).ReturnsAsync((AppUser?)null);

			// Act & Assert
			var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _sut.LoginAsync(request));
			Assert.Equal("Invalid credentials.", ex.Message);
		}

		[Fact]
		public async Task LoginAsync_WhenPasswordIsIncorrect_ShouldThrowUnauthorized()
		{
			// Arrange
			var request = new LoginRequest { Email = "test@test.com", Password = "WrongPassword!" };
			var user = new AppUser { Email = "test@test.com" };

			_mockUserManager.Setup(um => um.FindByEmailAsync(request.Email)).ReturnsAsync(user);
			_mockUserManager.Setup(um => um.CheckPasswordAsync(user, request.Password)).ReturnsAsync(false);

			// Act & Assert
			var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _sut.LoginAsync(request));
			Assert.Equal("Invalid credentials.", ex.Message);
		}

		[Fact]
		public async Task RegisterAsync_WhenUsernameTaken_ShouldThrowInvalidOperationException()
		{
			// Arrange
			var request = new RegisterRequest { Username = "takenUser", Email = "test@test.com", Password = "Password123!" };

			_mockUserManager.Setup(um => um.FindByNameAsync(request.Username)).ReturnsAsync(new AppUser());

			// Act & Assert
			var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.RegisterAsync(request));
			Assert.Equal("Username is already taken.", ex.Message);
		}
	}
}