using PollSystem.Models.DTOs;

namespace PollSystem.Services.Interfaces
{
    public interface ITicTacToeService
    {
        Task<TicTacToeGameDto?> GetActiveGameAsync(Guid userId, CancellationToken cancellationToken = default);
        Task<TicTacToeGameDto> StartGameAsync(Guid userId, CancellationToken cancellationToken = default);
        Task<TicTacToeGameDto> MakeMoveAsync(Guid userId, Guid gameId, int cellIndex, CancellationToken cancellationToken = default);
    }
}
