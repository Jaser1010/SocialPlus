using FluentAssertions;
using SocialPluse.Shared.DTOs.Comments;
using SocialPluse.Shared.DTOs.Posts;
using System.Net;
using System.Net.Http.Json;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class CommentsControllerTests : BaseIntegrationTest
	{
		public CommentsControllerTests(SocialPluseApiFactory factory) : base(factory) { }

		private async Task<Guid> CreateTestPostAsync()
		{
			var request = new CreatePostRequest { Text = "A post to be commented on." };
			var response = await Client.PostAsJsonAsync("/api/posts", request);
			response.EnsureSuccessStatusCode();

			var post = await response.Content.ReadFromJsonAsync<PostDto>();
			return post!.Id;
		}

		[Fact]
		public async Task AddComment_WhenValidPayload_ShouldReturnOk()
		{
			// Arrange
			var postId = await CreateTestPostAsync();
			var request = new CreateCommentRequest { Text = "This is a test comment!" };

			// Act
			var response = await Client.PostAsJsonAsync($"/api/posts/{postId}/comments", request);

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
		}

		[Fact]
		public async Task GetComments_WhenCommentsExist_ShouldReturnList()
		{
			// Arrange
			var postId = await CreateTestPostAsync();
			var request = new CreateCommentRequest { Text = "My first comment." };
			await Client.PostAsJsonAsync($"/api/posts/{postId}/comments", request);

			// Act
			var response = await Client.GetAsync($"/api/posts/{postId}/comments?limit=10");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);

			// If your GetComments API returns a wrapper (like a PaginatedList), you might need to adjust this type
			var responseContent = await response.Content.ReadAsStringAsync();
			responseContent.Should().Contain("My first comment.");
		}
	}
}