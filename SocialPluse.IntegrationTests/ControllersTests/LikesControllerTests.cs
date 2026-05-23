using FluentAssertions;
using SocialPluse.Shared.DTOs.Posts;
using System.Net;
using System.Net.Http.Json;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class LikesControllerTests : BaseIntegrationTest
	{
		public LikesControllerTests(SocialPluseApiFactory factory) : base(factory) { }

		// Helper method to setup the required state
		private async Task<Guid> CreateTestPostAsync()
		{
			var request = new CreatePostRequest { Text = "A post to be liked." };
			var response = await Client.PostAsJsonAsync("/api/posts", request);
			response.EnsureSuccessStatusCode();

			var post = await response.Content.ReadFromJsonAsync<PostDto>();
			return post!.Id;
		}

		[Fact]
		public async Task LikePost_WhenValid_ShouldReturnOk()
		{
			// Arrange
			var postId = await CreateTestPostAsync();

			// Act
			var response = await Client.PostAsync($"/api/posts/{postId}/likes", null);

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
		}

		[Fact]
		public async Task UnlikePost_WhenPreviouslyLiked_ShouldReturnNoContent()
		{
			// Arrange
			var postId = await CreateTestPostAsync();
			await Client.PostAsync($"/api/posts/{postId}/likes", null); // Like it first

			// Act
			var response = await Client.DeleteAsync($"/api/posts/{postId}/likes");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		}
	}
}