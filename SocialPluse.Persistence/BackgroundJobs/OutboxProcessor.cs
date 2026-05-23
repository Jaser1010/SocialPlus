using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SocialPluse.Services.Abstraction.IService;

namespace SocialPluse.Persistence.BackgroundJobs
{
	public class OutboxProcessor : BackgroundService
	{
		private readonly IOutboxDispatcher _dispatcher;
		private readonly ILogger<OutboxProcessor> _logger;

		public OutboxProcessor(
			IOutboxDispatcher dispatcher,
			ILogger<OutboxProcessor> logger)
		{
			_dispatcher = dispatcher;
			_logger = logger;
		}

		protected override async Task ExecuteAsync(
			CancellationToken stoppingToken)
		{
			while (!stoppingToken.IsCancellationRequested)
			{
				try
				{
					await _dispatcher.DispatchPendingMessagesAsync(
						stoppingToken);
				}
				catch (Exception ex)
				{
					_logger.LogError(
						ex,
						"Critical failure in OutboxProcessor.");
				}

				await Task.Delay(
					TimeSpan.FromSeconds(10),
					stoppingToken);
			}
		}
	}
}