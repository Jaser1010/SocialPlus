using FluentAssertions;
using SocialPluse.Domain.Entities;
using SocialPluse.Shared.DTOs.Posts;
using System.Net;
using System.Net.Http.Json;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class PostsControllerTests : BaseIntegrationTest
	{
		public PostsControllerTests(SocialPluseApiFactory factory) : base(factory) { }


		
		[Fact]
		public async Task CreatePost_WhenValidPayload_ShouldPersistToDatabase()
		{
			// Act
			var request = new CreatePostRequest { Text = "Integration testing is powerful!" };
			var response = await Client.PostAsJsonAsync("/api/posts", request);

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.Created);

			var createdPost = await response.Content.ReadFromJsonAsync<PostDto>();
			createdPost.Should().NotBeNull();
			createdPost!.Text.Should().Be(request.Text);
		}
		
		[Fact]
		public async Task GetPost_WhenExists_ShouldReturnPost()
		{
			// 1. Create a post
			var createResponse = await Client.PostAsJsonAsync("/api/posts", new CreatePostRequest { Text = "Fetch me!" });

			// --- STOP HERE --- If this fails, the test stops and tells you WHY (the 401)
			createResponse.EnsureSuccessStatusCode();
			var createdPost = await createResponse.Content.ReadFromJsonAsync<PostDto>();

			// 2. Fetch it
			var getResponse = await Client.GetAsync($"/api/posts/{createdPost!.Id}");

			// 3. Assert
			getResponse.EnsureSuccessStatusCode(); // This gives you a clear error if it's 401
			var fetchedPost = await getResponse.Content.ReadFromJsonAsync<PostDto>();
			fetchedPost!.Id.Should().Be(createdPost.Id);
		}

		[Fact]
		public async Task DeletePost_WhenOwner_ShouldReturnNoContent()
		{
			// 1. Create a post
			var createResponse = await Client.PostAsJsonAsync("/api/posts", new CreatePostRequest { Text = "Delete me!" });
			createResponse.EnsureSuccessStatusCode();

			// 2. Extract the Id from the response body
			var createdPost = await createResponse.Content.ReadFromJsonAsync<PostDto>();

			// Ensure we actually got an Id back
			var postId = createdPost!.Id;

			// 3. Delete it using that specific postId
			var deleteResponse = await Client.DeleteAsync($"/api/posts/{postId}");

			// 4. Assert
			deleteResponse.EnsureSuccessStatusCode();
			deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
		}
	}
}