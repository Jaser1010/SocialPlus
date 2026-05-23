using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SocialPluse.Domain.Entities;
using SocialPluse.IntegrationTests.Authentication;
using SocialPluse.Persistence.DbContexts;
using SocialPluse.Persistence.IdentityData.Entities;
using System.Net;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class BlocksControllerTests : BaseIntegrationTest
	{
		private readonly IServiceProvider _services;

		public BlocksControllerTests(SocialPluseApiFactory factory) : base(factory)
		{
			_services = factory.Services;
		}

		private async Task<Guid> SeedTargetUserAsync()
		{
			var targetId = Guid.NewGuid();
			using var scope = _services.CreateScope();
			var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

			dbContext.Users.Add(new AppUser
			{
				Id = targetId,
				UserName = $"block_target_{targetId:N}",
				Email = $"block_{targetId:N}@test.com"
			});

			await dbContext.SaveChangesAsync();
			return targetId;
		}

		[Fact]
		public async Task BlockUser_WhenUserExists_ShouldReturnOk()
		{
			// Arrange
			var targetId = await SeedTargetUserAsync();

			// Act
			var response = await Client.PostAsync($"/api/blocks/{targetId}", null);

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
		}

		[Fact]
		public async Task UnblockUser_WhenBlocked_ShouldReturnNoContent()
		{
			// Arrange - Seed the target user AND the block relationship directly
			var targetId = await SeedTargetUserAsync();
			using (var scope = _services.CreateScope())
			{
				var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
				dbContext.Blocks.Add(new Block
				{
					BlockerId = Guid.Parse(TestAuthHandler.TestUserId),
					BlockedId = targetId,
					CreatedAt = DateTime.UtcNow
				});
				await dbContext.SaveChangesAsync();
			}

			// Act
			var response = await Client.DeleteAsync($"/api/blocks/{targetId}");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		}
	}
}