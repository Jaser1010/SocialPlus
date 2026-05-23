using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SocialPluse.Persistence.DbContexts;
using SocialPluse.Persistence.IdentityData.Entities;
using System.Net;
using System.Net.Http.Json;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class FollowsControllerTests : BaseIntegrationTest
	{
		private readonly IServiceProvider _services;

		public FollowsControllerTests(SocialPluseApiFactory factory) : base(factory)
		{
			_services = factory.Services;
		}

		// Helper to seed a user directly into the DB so we have someone to follow
		private async Task<Guid> CreateTargetUserAsync()
		{
			var targetUserId = Guid.NewGuid();
			using var scope = _services.CreateScope();
			var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

			dbContext.Users.Add(new AppUser
			{
				Id = targetUserId,
				UserName = $"target_{targetUserId:N}",
				Email = $"{targetUserId:N}@test.com"
			});

			await dbContext.SaveChangesAsync();
			return targetUserId;
		}

		[Fact]
		public async Task Follow_WhenUserExists_ShouldReturnOk()
		{
			// Arrange
			var targetId = await CreateTargetUserAsync();

			// Act
			var response = await Client.PostAsync($"/api/follows/{targetId}", null);

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
		}

		[Fact]
		public async Task GetFollowStatus_ShouldReturnTrue_AfterFollowing()
		{
			// Arrange
			var targetId = await CreateTargetUserAsync();
			await Client.PostAsync($"/api/follows/{targetId}", null); // Follow them

			// Act
			var response = await Client.GetAsync($"/api/follows/{targetId}/status");

			// Assert
			response.EnsureSuccessStatusCode();
			var content = await response.Content.ReadAsStringAsync();
			content.Should().Contain("true"); // Checks the { isFollowing: true } JSON payload
		}

		[Fact]
		public async Task Unfollow_WhenFollowing_ShouldReturnNoContent()
		{
			// Arrange
			var targetId = await CreateTargetUserAsync();
			await Client.PostAsync($"/api/follows/{targetId}", null); // Follow them first

			// Act
			var response = await Client.DeleteAsync($"/api/follows/{targetId}");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		}
	}
}