using Microsoft.EntityFrameworkCore;
using PollSystem.Data;
using PollSystem.Models.Entities;
using PollSystem.Repositories.Interfaces;

namespace PollSystem.Repositories
{
    public sealed class TicTacToeRepository : RepositoryBase<TicTacToeGame>, ITicTacToeRepository
    {
        public TicTacToeRepository(AppDbContext dbContext) : base(dbContext)
        {
        }

        public async Task<TicTacToeGame?> GetActiveByUserIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            return await DbSet
                .Where(game => game.UserId == userId && game.Status == TicTacToeStatus.InProgress)
                .OrderByDescending(game => game.CreatedAtUtc)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<TicTacToeGame?> GetByIdForUserAsync(
            Guid gameId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            return await DbSet
                .FirstOrDefaultAsync(game => game.Id == gameId && game.UserId == userId, cancellationToken);
        }
    }
}
