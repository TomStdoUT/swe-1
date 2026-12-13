using Moq;
using PollSystem.Models.Entities;
using PollSystem.Models.Exceptions;
using PollSystem.Repositories.Interfaces;
using PollSystem.Services;

namespace PollSystem.Tests.Unit
{
    public class TicTacToeTests
    {
        private static readonly int[] CornerIndices = { 0, 2, 6, 8 };

        [Fact]
        public void Constructor_EmptyUserId_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new TicTacToeGame(Guid.Empty));
        }

        [Fact]
        public void Constructor_ValidUser_SetsBet30AndPlacesBotCornerMove()
        {
            var userId = Guid.NewGuid();
            var game = new TicTacToeGame(userId);

            Assert.Equal(userId, game.UserId);
            Assert.Equal(TicTacToeGame.FixedBet, game.BetAmount);
            Assert.Equal(30, game.BetAmount);
            Assert.Equal(TicTacToeStatus.InProgress, game.Status);
            Assert.Null(game.CompletedAtUtc);
            Assert.Equal(9, game.Board.Length);
            Assert.Equal(1, game.Board.Count(c => c == 'O'));
            Assert.Equal(0, game.Board.Count(c => c == 'X'));
            Assert.Contains(game.Board.IndexOf('O'), CornerIndices);
        }

        [Fact]
        public void ApplyHumanMoveAndBotReply_ValidMove_PlacesXAndBotReplies()
        {
            var game = new TicTacToeGame(Guid.NewGuid());
            var firstOpenIndex = game.Board.IndexOf('.');

            game.ApplyHumanMoveAndBotReply(firstOpenIndex);

            Assert.Equal(0, game.GetPayoutPoints());
            Assert.Contains('X', game.Board);
            Assert.True(game.Board.Count(c => c == 'X') >= 1);
            Assert.True(game.Board.Count(c => c == 'O') >= 1);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(9)]
        public void ApplyHumanMoveAndBotReply_OutOfRangeIndex_ThrowsArgumentOutOfRangeException(int index)
        {
            var game = new TicTacToeGame(Guid.NewGuid());

            Assert.Throws<ArgumentOutOfRangeException>(() => game.ApplyHumanMoveAndBotReply(index));
        }

        [Fact]
        public void ApplyHumanMoveAndBotReply_OccupiedCell_ThrowsInvalidOperationException()
        {
            var game = new TicTacToeGame(Guid.NewGuid());
            var botCell = game.Board.IndexOf('O');

            Assert.Throws<InvalidOperationException>(() => game.ApplyHumanMoveAndBotReply(botCell));
        }

        [Fact]
        public void ApplyHumanMoveAndBotReply_GameNotInProgress_ThrowsInvalidOperationException()
        {
            var game = new TicTacToeGame(Guid.NewGuid())
            {
                Status = TicTacToeStatus.Draw
            };
            var openCell = game.Board.IndexOf('.');

            Assert.Throws<InvalidOperationException>(() => game.ApplyHumanMoveAndBotReply(openCell));
        }

        [Fact]
        public void ApplyHumanMoveAndBotReply_HumanCompletesThreeInRow_ReturnsWinPayout60()
        {
            var game = new TicTacToeGame(Guid.NewGuid())
            {
                Board = "XX.OO...."
            };

            game.ApplyHumanMoveAndBotReply(2);

            Assert.Equal(TicTacToeStatus.Won, game.Status);
            Assert.Equal(60, game.GetPayoutPoints());
            Assert.NotNull(game.CompletedAtUtc);
        }

        [Fact]
        public void ApplyHumanMoveAndBotReply_BotCompletesThreeInRow_ReturnsLossPayout0()
        {
            var game = new TicTacToeGame(Guid.NewGuid())
            {
                Board = "OO.XX...."
            };

            game.ApplyHumanMoveAndBotReply(6);

            Assert.Equal(TicTacToeStatus.Lost, game.Status);
            Assert.Equal(0, game.GetPayoutPoints());
            Assert.NotNull(game.CompletedAtUtc);
        }

        [Fact]
        public void ApplyHumanMoveAndBotReply_LastMoveDraws_ReturnsDrawPayout30()
        {
            var game = new TicTacToeGame(Guid.NewGuid())
            {
                Board = "XOXOX.OXO"
            };

            game.ApplyHumanMoveAndBotReply(5);

            Assert.Equal(TicTacToeStatus.Draw, game.Status);
            Assert.Equal(30, game.GetPayoutPoints());
            Assert.NotNull(game.CompletedAtUtc);
        }

        [Theory]
        [InlineData(TicTacToeStatus.InProgress, 0)]
        [InlineData(TicTacToeStatus.Won, 60)]
        [InlineData(TicTacToeStatus.Draw, 30)]
        [InlineData(TicTacToeStatus.Lost, 0)]
        public void GetPayoutPoints_AllStatuses_ReturnsExpectedPayout(TicTacToeStatus status, int expected)
        {
            var game = new TicTacToeGame(Guid.NewGuid()) { Status = status };

            Assert.Equal(expected, game.GetPayoutPoints());
        }

        [Fact]
        public async Task TicTacToeService_StartAndMoveFlow_UpdatesPointsAndPayouts()
        {
            var ticTacToeRepo = new Mock<ITicTacToeRepository>();
            var userRepo = new Mock<IUserRepository>();
            var unitOfWork = new Mock<IUnitOfWork>();
            var sut = new TicTacToeService(ticTacToeRepo.Object, userRepo.Object, unitOfWork.Object);

            var user = new User("alice", "hash", 100);
            TicTacToeGame? storedGame = null;

            userRepo.Setup(r => r.FindByIdAsync(user.Id)).ReturnsAsync(user);
            ticTacToeRepo.Setup(r => r.GetActiveByUserIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => storedGame);
            ticTacToeRepo.Setup(r => r.Add(It.IsAny<TicTacToeGame>()))
                .Callback<TicTacToeGame>(g => storedGame = g);
            ticTacToeRepo.Setup(r => r.GetByIdForUserAsync(It.IsAny<Guid>(), user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync((Guid id, Guid _, CancellationToken _) =>
                    storedGame != null && storedGame.Id == id ? storedGame : null);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                sut.StartGameAsync(Guid.NewGuid()));

            var started = await sut.StartGameAsync(user.Id);
            Assert.Equal(70, user.PointsBalance);
            Assert.Equal(70, started.RemainingPointsBalance);
            Assert.Equal(TicTacToeStatus.InProgress, started.Status);
            unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);

            var resumed = await sut.StartGameAsync(user.Id);
            Assert.Equal(started.GameId, resumed.GameId);
            Assert.Equal(70, user.PointsBalance);

            storedGame!.Board = "XX.OO....";
            var wonDto = await sut.MakeMoveAsync(
                user.Id,
                started.GameId,
                2);

            Assert.Equal(TicTacToeStatus.Won, wonDto.Status);
            Assert.Equal(60, wonDto.PayoutPoints);
            Assert.Equal(130, user.PointsBalance);
            Assert.Equal(130, wonDto.RemainingPointsBalance);
            unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
        }

        [Fact]
        public async Task TicTacToeService_InsufficientPoints_ThrowsPollDomainException()
        {
            var ticTacToeRepo = new Mock<ITicTacToeRepository>();
            var userRepo = new Mock<IUserRepository>();
            var unitOfWork = new Mock<IUnitOfWork>();
            var sut = new TicTacToeService(ticTacToeRepo.Object, userRepo.Object, unitOfWork.Object);

            var poorUser = new User("poor", "hash", 20);
            userRepo.Setup(r => r.FindByIdAsync(poorUser.Id)).ReturnsAsync(poorUser);
            ticTacToeRepo.Setup(r => r.GetActiveByUserIdAsync(poorUser.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync((TicTacToeGame?)null);

            var ex = await Assert.ThrowsAsync<PollDomainException>(() =>
                sut.StartGameAsync(poorUser.Id));
            Assert.Equal("INSUFFICIENT_POINTS", ex.ErrorCode);
        }
    }
}