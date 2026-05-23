using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SocialPluse.Domain.Entities;
using SocialPluse.Persistence.DbContexts;
using SocialPluse.Services.Abstraction.IService;
using System.Text.Json;

namespace SocialPluse.Persistence.BackgroundJobs
{
	public class OutboxDispatcher : IOutboxDispatcher
	{
		private readonly IServiceProvider _serviceProvider;
		private readonly ILogger<OutboxDispatcher> _logger;

		public OutboxDispatcher(
			IServiceProvider serviceProvider,
			ILogger<OutboxDispatcher> logger)
		{
			_serviceProvider = serviceProvider;
			_logger = logger;
		}

		public async Task DispatchPendingMessagesAsync(
			CancellationToken cancellationToken = default)
		{
			using var scope = _serviceProvider.CreateScope();

			var dbContext =
				scope.ServiceProvider.GetRequiredService<AppDbContext>();

			var handlers =
				scope.ServiceProvider
					.GetServices<IOutboxMessageHandler>();

			var handlerMap =
				handlers.ToDictionary(
					h => h.HandledMessageType);

			var messages = await dbContext.OutboxMessages
				.FromSqlRaw(@"
					SELECT *
					FROM ""OutboxMessages""
					WHERE ""ProcessedOnUtc"" IS NULL
					ORDER BY ""OccurredOnUtc""
					FOR UPDATE SKIP LOCKED
					LIMIT 20")
				.ToListAsync(cancellationToken);

			if (messages.Count == 0)
			{
				return;
			}

			foreach (var message in messages)
			{
				try
				{
					var alreadyProcessed =
						await dbContext.IdempotentRecords
							.AnyAsync(
								r => r.Id == message.Id,
								cancellationToken);

					if (alreadyProcessed)
					{
						_logger.LogInformation(
							"Idempotency shield activated for message {MessageId}",
							message.Id);

						message.ProcessedOnUtc = DateTime.UtcNow;

						await dbContext.SaveChangesAsync(cancellationToken);

						continue;
					}

					if (!handlerMap.TryGetValue(
						message.Type,
						out var handler))
					{
						message.Error =
							$"No handler registered for message type '{message.Type}'";

						await dbContext.SaveChangesAsync(cancellationToken);

						continue;
					}

					using var document =
						JsonDocument.Parse(message.Content);

					await using var transaction =
						await dbContext.Database
							.BeginTransactionAsync(cancellationToken);

					await handler.HandleAsync(
						message.Id,
						document,
						cancellationToken);

					var shieldRecord =
						IdempotentRecord.Create(
							message.Id,
							message.Type);

					dbContext.IdempotentRecords.Add(shieldRecord);

					message.ProcessedOnUtc = DateTime.UtcNow;

					await dbContext.SaveChangesAsync(cancellationToken);

					await transaction.CommitAsync(cancellationToken);
				}
				catch (Exception ex)
				{
					message.Error = ex.ToString();

					await dbContext.SaveChangesAsync(cancellationToken);

					_logger.LogError(
						ex,
						"Failed processing outbox message {MessageId}",
						message.Id);
				}
			}
		}
	}
}