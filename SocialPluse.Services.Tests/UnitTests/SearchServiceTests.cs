using Moq;
using SocialPluse.Domain.Entities;
using SocialPluse.Services.Abstraction.IRepositories;
using SocialPluse.Services.Services;
using SocialPluse.Shared.DTOs.Users;

namespace SocialPluse.Services.Tests.UnitTests
{
	public class SearchServiceTests
	{
		private readonly Mock<ISearchRepository> _mockSearchRepo;
		private readonly Mock<IUserRepository> _mockUserRepo;
		private readonly SearchService _sut;

		public SearchServiceTests()
		{
			_mockSearchRepo = new Mock<ISearchRepository>();
			_mockUserRepo = new Mock<IUserRepository>();

			_sut = new SearchService(
				_mockSearchRepo.Object,
				_mockUserRepo.Object);
		}

		[Fact]
		public async Task SearchPostsAsync_ShouldSanitizeQueryAndFetch()
		{
			var query = "<script>alert('xss')</script>";
			var limit = 10;

			_mockSearchRepo
				.Setup(r => r.SearchPostsAsync(It.IsAny<string>(), limit))
				.ReturnsAsync(new List<Post>());

			await _sut.SearchPostsAsync(query, limit);

			_mockSearchRepo.Verify(
				r => r.SearchPostsAsync(
					It.Is<string>(s => !s.Contains("<")),
					limit),
				Times.Once);
		}

		[Fact]
		public async Task SearchUsersAsync_ShouldFetchUsers()
		{
			// Arrange
			var query = "jaser";

			_mockSearchRepo
				.Setup(r => r.SearchUsersAsync(query, 5))
				.ReturnsAsync(new List<UserProfileDto>());

			// Act
			var result = await _sut.SearchUsersAsync(query, 5);

			// Assert
			Assert.NotNull(result);

			_mockSearchRepo.Verify(
				r => r.SearchUsersAsync(query, 5),
				Times.Once);
		}
	}
}