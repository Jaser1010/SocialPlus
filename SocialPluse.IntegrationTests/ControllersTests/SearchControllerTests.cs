using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SocialPluse.Domain.Entities;
using SocialPluse.IntegrationTests.Authentication;
using SocialPluse.Persistence.DbContexts;
using SocialPluse.Persistence.IdentityData.Entities;
using System.Net;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class SearchControllerTests : BaseIntegrationTest
	{
		private readonly IServiceProvider _services;

		public SearchControllerTests(SocialPluseApiFactory factory) : base(factory)
		{
			_services = factory.Services;
		}

		[Fact]
		public async Task SearchPosts_WhenQueryMatches_ShouldReturnResults()
		{
			// Arrange - Seed directly (Using the globally guaranteed Test User!)
			var uniqueText = $"Searchable_{Guid.NewGuid():N}";
			var existingAuthorId = Guid.Parse(TestAuthHandler.TestUserId);

			using (var scope = _services.CreateScope())
			{
				var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

				// We completely bypass creating a user and just use the guaranteed existing one
				dbContext.Posts.Add(new Post
				{
					Id = Guid.NewGuid(),
					AuthorId = existingAuthorId,
					Text = uniqueText,
					CreatedAt = DateTime.UtcNow
				});

				await dbContext.SaveChangesAsync();
			}

			// Act
			var response = await Client.GetAsync($"/api/search/posts?q={uniqueText}");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
			var content = await response.Content.ReadAsStringAsync();
			content.Should().Contain(uniqueText);
		}

		[Fact]
		public async Task SearchUsers_WhenQueryMatches_ShouldReturnResults()
		{
			// Arrange - Seed directly
			var uniqueUsername = $"findme_{Guid.NewGuid():N}";
			using (var scope = _services.CreateScope())
			{
				var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
				dbContext.Users.Add(new AppUser
				{
					Id = Guid.NewGuid(),
					UserName = uniqueUsername,
					Email = $"{uniqueUsername}@test.com"
				});
				await dbContext.SaveChangesAsync();
			}

			// Act
			var response = await Client.GetAsync($"/api/search/users?q={uniqueUsername}");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
			var content = await response.Content.ReadAsStringAsync();
			content.Should().Contain(uniqueUsername);
		}
	}
}