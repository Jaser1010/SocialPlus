using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SocialPluse.Domain.Entities;
using SocialPluse.IntegrationTests.Authentication;
using SocialPluse.Persistence.DbContexts;
using SocialPluse.Persistence.IdentityData.Entities;
using SocialPluse.Shared.DTOs.Safety;
using System.Net;
using System.Net.Http.Json;

namespace SocialPluse.IntegrationTests.ControllersTests
{
	public class ReportsControllerTests : BaseIntegrationTest
	{
		private readonly IServiceProvider _services;

		public ReportsControllerTests(SocialPluseApiFactory factory) : base(factory)
		{
			_services = factory.Services;
		}

		[Fact]
		public async Task ReportUser_WhenValidPayload_ShouldReturnOk()
		{
			// Arrange
			var targetId = Guid.NewGuid();
			using (var scope = _services.CreateScope())
			{
				var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
				dbContext.Users.Add(new AppUser
				{
					Id = targetId,
					UserName = $"report_target_{targetId:N}",
					Email = $"report_{targetId:N}@test.com"
				});
				await dbContext.SaveChangesAsync();
			}

			var request = new CreateReportRequest
			{
				TargetType = "user",
				TargetId = targetId,
				Reason = "Inappropriate content in bio."
			};

			// Act
			var response = await Client.PostAsJsonAsync("/api/reports", request);

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
		}

		[Fact]
		public async Task GetMyReports_WhenReportsExist_ShouldReturnList()
		{
			// Arrange - Seed the report directly
			var uniqueReason = $"Spam_{Guid.NewGuid():N}";
			using (var scope = _services.CreateScope())
			{
				var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
				dbContext.Reports.Add(new Report
				{
					Id = Guid.NewGuid(),
					ReporterId = Guid.Parse(TestAuthHandler.TestUserId),
					TargetType = "post",
					TargetId = Guid.NewGuid(),
					Reason = uniqueReason,
					Status = "pending",
					CreatedAt = DateTime.UtcNow
				});
				await dbContext.SaveChangesAsync();
			}

			// Act
			var response = await Client.GetAsync("/api/reports/me");

			// Assert
			response.StatusCode.Should().Be(HttpStatusCode.OK);
			var content = await response.Content.ReadAsStringAsync();
			content.Should().Contain(uniqueReason);
		}
	}
}