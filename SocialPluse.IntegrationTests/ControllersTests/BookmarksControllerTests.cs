using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SocialPluse.Domain.Entities;
using SocialPluse.Persistence.DbContexts;
using SocialPluse.IntegrationTests.Authentication;
using System.Net;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class BookmarksControllerTests : BaseIntegrationTest
	{
		private readonly IServiceProvider _services;

		public BookmarksControllerTests(SocialPluseApiFactory factory) : base(factory)
		{
			_services = factory.Services;
		}

		private async Task<Guid> SeedPostDirectlyAsync(string text)
		{
			var postId = Guid.NewGuid();
			using var scope = _services.CreateScope();
			var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

			dbContext.Posts.Add(new Post
			{
				Id = postId,
				// The TestUser is seeded in the Factory, so we can use them as the author
				AuthorId = Guid.Parse(TestAuthHandler.TestUserId),
				Text = text,
				CreatedAt = DateTime.UtcNow
			});

			await dbContext.SaveChangesAsync();
			return postId;
		}

		[Fact]
		public async Task ToggleBookmark_WhenPostExists_ShouldReturnOk()
		{
			// Arrange - 100% isolated from the PostsController
			var postId = await SeedPostDirectlyAsync("A post to bookmark.");

			// Act
			var response = await Client.PostAsync($"/api/posts/{postId}/bookmark?shouldBookmark=true", null);

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
		}

		[Fact]
		public async Task GetBookmarks_WhenBookmarked_ShouldReturnList()
		{
			// Arrange
			var postId = await SeedPostDirectlyAsync("My favorite post.");

			// We can use the endpoint here because ToggleBookmark is the feature we need to pre-load the DB, 
			// though a true purist would seed the Bookmark entity directly too!
			await Client.PostAsync($"/api/posts/{postId}/bookmark?shouldBookmark=true", null);

			// Act
			var response = await Client.GetAsync("/api/bookmarks?limit=10");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
			var content = await response.Content.ReadAsStringAsync();
			content.Should().Contain("My favorite post.");
		}
	}
}