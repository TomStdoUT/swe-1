using System.Collections.Concurrent;
using PollSystem.Models.DTOs;
using PollSystem.Models.Entities;
using PollSystem.Monitoring;
using PollSystem.Repositories.Interfaces;
using PollSystem.Services.Interfaces;

namespace PollSystem.Services
{
    public sealed class TicTacToeService : ITicTacToeService
    {
        private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> UserLocks = new();

        private readonly ITicTacToeRepository _gameRepo;
        private readonly IUserRepository _userRepo;
        private readonly IUnitOfWork _unitOfWork;

        public TicTacToeService(
            ITicTacToeRepository gameRepo,
            IUserRepository userRepo,
            IUnitOfWork unitOfWork)
        {
            _gameRepo = gameRepo;
            _userRepo = userRepo;
            _unitOfWork = unitOfWork;
        }

        public async Task<TicTacToeGameDto?> GetActiveGameAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            var user = await _userRepo.FindByIdAsync(userId, cancellationToken);
            if (user is null)
                throw new UnauthorizedAccessException("User not found.");

            var activeGame = await _gameRepo.GetActiveByUserIdAsync(userId, cancellationToken);
            return activeGame is null ? null : MapToDto(activeGame, user.PointsBalance);
        }

        public async Task<TicTacToeGameDto> StartGameAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            var userLock = UserLocks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
            await userLock.WaitAsync(cancellationToken);

            try
            {
                var user = await _userRepo.FindByIdAsync(userId, cancellationToken);
                if (user is null)
                    throw new UnauthorizedAccessException("User not found.");

                var existingActive = await _gameRepo.GetActiveByUserIdAsync(userId, cancellationToken);
                if (existingActive is not null)
                    throw new InvalidOperationException("You already have an active Tic-Tac-Toe game in progress.");

                if (user.PointsBalance < TicTacToeGame.FixedBet)
                    throw new InvalidOperationException($"Insufficient points balance (requires {TicTacToeGame.FixedBet} points).");

                user.PointsBalance -= TicTacToeGame.FixedBet;

                var game = new TicTacToeGame(user.Id);
                _gameRepo.Add(game);

                await _unitOfWork.SaveChangesAsync(cancellationToken);
                PollMetrics.TicTacToeGamesStarted.Add(1);

                return MapToDto(game, user.PointsBalance);
            }
            finally
            {
                userLock.Release();
            }
        }

        public async Task<TicTacToeGameDto> MakeMoveAsync(
            Guid userId,
            Guid gameId,
            int cellIndex,
            CancellationToken cancellationToken = default)
        {
            var userLock = UserLocks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
            await userLock.WaitAsync(cancellationToken);

            try
            {
                var user = await _userRepo.FindByIdAsync(userId, cancellationToken);
                if (user is null)
                    throw new UnauthorizedAccessException("User not found.");

                var game = await _gameRepo.GetByIdForUserAsync(gameId, userId, cancellationToken);
                if (game is null)
                    throw new KeyNotFoundException("Tic-Tac-Toe game not found.");

                var previousStatus = game.Status;
                game.ApplyHumanMoveAndBotReply(cellIndex);

                var completed = previousStatus == TicTacToeStatus.InProgress && game.Status != TicTacToeStatus.InProgress;
                var payout = 0;
                if (completed)
                {
                    payout = game.GetPayoutPoints();
                    if (payout > 0)
                    {
                        user.PointsBalance += payout;
                    }
                }

                await _unitOfWork.SaveChangesAsync(cancellationToken);
                if (completed)
                {
                    PollMetrics.TicTacToeGamesCompleted.Add(1);
                }

                return MapToDto(game, user.PointsBalance, payout);
            }
            finally
            {
                userLock.Release();
            }
        }

        private static TicTacToeGameDto MapToDto(TicTacToeGame game, int remainingPoints, int payoutPoints = 0) =>
            new(
                GameId: game.Id,
                Board: game.Board,
                Status: game.Status,
                BetAmount: game.BetAmount,
                PayoutPoints: payoutPoints > 0 ? payoutPoints : game.GetPayoutPoints(),
                RemainingPointsBalance: remainingPoints,
                CreatedAtUtc: game.CreatedAtUtc,
                CompletedAtUtc: game.CompletedAtUtc
            );
    }
}
