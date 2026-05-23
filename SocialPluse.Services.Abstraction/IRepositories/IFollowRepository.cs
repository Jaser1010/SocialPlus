using Microsoft.EntityFrameworkCore.Storage;
using SocialPluse.Domain.Entities;

namespace SocialPluse.Services.Abstraction.IRepositories
{
	public interface IFollowRepository
	{
		Task<Follow?> GetFollowAsync(Guid followerId, Guid followeeId);
		Task<bool> IsFollowingAsync(Guid followerId, Guid followeeId);
		Task AddAsync(Follow follow);
		void Remove(Follow follow);
		Task<int> SaveChangesAsync();
		Task<IDbContextTransaction> BeginTransactionAsync();

		Task<(int Followers, int Following)> GetFollowStatsAsync(Guid userId);

		Task<List<Guid>> GetRecommendedUserIdsAsync(Guid userId, int limit);

		Task<IEnumerable<Guid>> GetFollowerIdsAsync(Guid followeeId, CancellationToken cancellationToken = default);
	}
}