using Moq;
using SocialPluse.Domain.Entities;
using SocialPluse.Domain.Enums;
using SocialPluse.Services.Abstraction.IRepositories;
using SocialPluse.Services.Abstraction.IService;
using SocialPluse.Services.Services;
using SocialPluse.Shared.DTOs.Notifications;

namespace SocialPluse.Services.Tests.UnitTests
{
	public class NotificationServiceTests
	{
		private readonly Mock<INotificationRepository> _mockRepo;
		private readonly Mock<IUserRepository> _mockUserRepo;
		private readonly Mock<INotificationSender> _mockSender;
		private readonly NotificationService _sut;

		public NotificationServiceTests()
		{
			_mockRepo = new Mock<INotificationRepository>();
			_mockUserRepo = new Mock<IUserRepository>();
			_mockSender = new Mock<INotificationSender>();
			_sut = new NotificationService(_mockRepo.Object, _mockUserRepo.Object, _mockSender.Object);
		}

		[Fact]
		public async Task CreateReportNotificationAsync_ShouldUseAnonymousActor()
		{
			// Act
			await _sut.CreateReportNotificationAsync(Guid.NewGuid(), Guid.NewGuid());

			// Assert: Use NotificationDto explicitly to satisfy the compiler and the Moq expression tree
			_mockRepo.Verify(r => r.AddAsync(It.Is<Notification>(n => n.Type == NotificationType.Report)), Times.Once);

			_mockSender.Verify(s => s.SendAsync(
				It.IsAny<Guid>(),
				It.Is<NotificationDto>(dto => dto.ActorUsername == "Anonymous")),
				Times.Once);
		}
	}
}