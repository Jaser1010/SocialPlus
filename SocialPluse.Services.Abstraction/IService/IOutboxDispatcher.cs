namespace SocialPluse.Services.Abstraction.IService
{
	public interface IOutboxDispatcher
	{
		Task DispatchPendingMessagesAsync(
			CancellationToken cancellationToken = default);
	}
}