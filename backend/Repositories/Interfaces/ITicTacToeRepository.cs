using PollSystem.Models.Entities;

namespace PollSystem.Repositories.Interfaces
{
    public interface ITicTacToeRepository : IRepository<TicTacToeGame>
    {
        Task<TicTacToeGame?> GetActiveByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
        Task<TicTacToeGame?> GetByIdForUserAsync(Guid gameId, Guid userId, CancellationToken cancellationToken = default);
    }
}
