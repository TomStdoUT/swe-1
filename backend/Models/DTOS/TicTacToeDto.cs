using System.ComponentModel.DataAnnotations;
using PollSystem.Models.Entities;

namespace PollSystem.Models.DTOs
{
    public sealed record TicTacToeMoveRequestDto(
        [Range(0, 8)] int CellIndex
    );

    public sealed record TicTacToeGameDto(
        Guid GameId,
        string Board,
        TicTacToeStatus Status,
        int BetAmount,
        int PayoutPoints,
        int RemainingPointsBalance,
        DateTime CreatedAtUtc,
        DateTime? CompletedAtUtc
    );
}
