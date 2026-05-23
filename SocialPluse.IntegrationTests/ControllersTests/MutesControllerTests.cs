using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SocialPluse.Persistence.DbContexts;
using SocialPluse.Persistence.IdentityData.Entities;
using System.Net;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class MutesControllerTests : BaseIntegrationTest
	{
		private readonly IServiceProvider _services;

		public MutesControllerTests(SocialPluseApiFactory factory) : base(factory)
		{
			_services = factory.Services;
		}

		private async Task<Guid> CreateTargetUserAsync()
		{
			var targetUserId = Guid.NewGuid();
			using var scope = _services.CreateScope();
			var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

			dbContext.Users.Add(new AppUser
			{
				Id = targetUserId,
				UserName = $"mute_target_{targetUserId:N}",
				Email = $"mute_{targetUserId:N}@test.com"
			});

			await dbContext.SaveChangesAsync();
			return targetUserId;
		}

		[Fact]
		public async Task MuteUser_WhenUserExists_ShouldReturnOk()
		{
			// Arrange
			var targetId = await CreateTargetUserAsync();

			// Act
			var response = await Client.PostAsync($"/api/mutes/{targetId}", null);

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
		}

		[Fact]
		public async Task UnmuteUser_WhenMuted_ShouldReturnNoContent()
		{
			// Arrange
			var targetId = await CreateTargetUserAsync();
			await Client.PostAsync($"/api/mutes/{targetId}", null); // Mute them first

			// Act
			var response = await Client.DeleteAsync($"/api/mutes/{targetId}");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		}
	}
}