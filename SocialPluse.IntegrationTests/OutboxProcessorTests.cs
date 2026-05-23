using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialPluse.Domain.Entities;
using SocialPluse.Persistence.DbContexts;
using SocialPluse.Persistence.IdentityData.Entities;
using SocialPluse.Services.Abstraction.IService;
using SocialPluse.Shared.DTOs.Posts;
using StackExchange.Redis;
using System.Net;
using System.Net.Http.Json;
using SocialPluse.IntegrationTests.Authentication;

namespace SocialPluse.IntegrationTests
{
	public class OutboxProcessorTests : BaseIntegrationTest
	{
		private readonly IServiceProvider _services;

		public OutboxProcessorTests(
			SocialPluseApiFactory factory)
			: base(factory)
		{
			_services = factory.Services;
		}

		[Fact]
		public async Task PostCreation_ShouldPublishOutboxMessage_AndDispatcherShouldExecuteCleanly()
		{
			// Arrange
			var testFollowerId = Guid.NewGuid();
			var authorId = Guid.Parse(TestAuthHandler.TestUserId);

			using (var arrangeScope = _services.CreateScope())
			{
				var dbContext =
					arrangeScope.ServiceProvider
						.GetRequiredService<AppDbContext>();

				await dbContext.Database.ExecuteSqlRawAsync(
					"""
					TRUNCATE TABLE "OutboxMessages" RESTART IDENTITY CASCADE;
					TRUNCATE TABLE "IdempotentRecords" RESTART IDENTITY CASCADE;
					""");

				// Ensure follower user exists
				var followerExists =
					await dbContext.Users
						.AnyAsync(u => u.Id == testFollowerId);

				if (!followerExists)
				{
					dbContext.Users.Add(new AppUser
					{
						Id = testFollowerId,
						UserName = "testfollower",
						Email = "follower@test.com"
					});
				}

				// Ensure follow relationship exists
				var followExists =
					await dbContext.Follows
						.AnyAsync(f =>
							f.FollowerId == testFollowerId &&
							f.FolloweeId == authorId);

				if (!followExists)
				{
					dbContext.Follows.Add(new Follow
					{
						FollowerId = testFollowerId,
						FolloweeId = authorId
					});
				}

				await dbContext.SaveChangesAsync();
			}

			// Act 1 - Create Post
			var request = new CreatePostRequest
			{
				Text = "Testing deterministic outbox execution!"
			};

			var response =
				await Client.PostAsJsonAsync(
					"/api/posts",
					request);

			response.StatusCode.Should()
				.Be(HttpStatusCode.Created);

			// Assert Phase A - Verify outbox message created
			Guid outboxMessageId;

			using (var assertionScope = _services.CreateScope())
			{
				var dbContext =
					assertionScope.ServiceProvider
						.GetRequiredService<AppDbContext>();

				var outboxMessage =
					await dbContext.OutboxMessages
						.AsNoTracking()
						.FirstOrDefaultAsync(m =>
							m.Type == "FanoutPostToFeed");

				outboxMessage.Should().NotBeNull();

				outboxMessage!.ProcessedOnUtc
					.Should()
					.BeNull();

				outboxMessage.Error
					.Should()
					.BeNull();

				outboxMessageId = outboxMessage.Id;
			}

			// Act 2 - Deterministically execute dispatcher
			using (var processingScope = _services.CreateScope())
			{
				var dispatcher =
					processingScope.ServiceProvider
						.GetRequiredService<IOutboxDispatcher>();

				await dispatcher.DispatchPendingMessagesAsync();
			}

			// Assert Phase B - Verify database state AFTER processing
			using (var verificationScope = _services.CreateScope())
			{
				var dbContext =
					verificationScope.ServiceProvider
						.GetRequiredService<AppDbContext>();

				var updatedMessage =
					await dbContext.OutboxMessages
						.AsNoTracking()
						.FirstAsync(m =>
							m.Id == outboxMessageId);

				updatedMessage.Error
					.Should()
					.BeNull(
						$"because processing should succeed. Error: {updatedMessage.Error}");

				updatedMessage.ProcessedOnUtc
					.Should()
					.NotBeNull();

				// Verify idempotency shield written
				var shieldExists =
					await dbContext.IdempotentRecords
						.AnyAsync(r =>
							r.Id == outboxMessageId);

				shieldExists.Should().BeTrue();
			}

			// Assert Phase C - Verify Redis fanout actually happened
			using (var redisScope = _services.CreateScope())
			{
				var redis =
					redisScope.ServiceProvider
						.GetRequiredService<IConnectionMultiplexer>();

				var db = redis.GetDatabase();

				var feedKey = $"feed:{testFollowerId}";

				var cacheExists =
					await db.KeyExistsAsync(feedKey);

				cacheExists.Should()
					.BeTrue(
						"because the post should be fanned out into the follower feed.");
			}
		}
	}
}