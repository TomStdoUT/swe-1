using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Moq;
using PollSystem.Controllers;
using PollSystem.Models.Common;
using PollSystem.Models.DTOs;
using PollSystem.Models.Entities;
using PollSystem.Repositories.Interfaces;
using PollSystem.Services;
using PollSystem.Services.Interfaces;

namespace PollSystem.Tests.Unit
{
    public class AdditionalBehaviorTests
    {
        private static JsonElement ToJson(object? value) =>
            JsonSerializer.SerializeToElement(value);

        [Fact]
        public void TicTacToeGame_BotBlocksHumanWinningThreat()
        {
            var game = new TicTacToeGame(Guid.NewGuid())
            {
                Board = "O...X...."
            };

            game.ApplyHumanMoveAndBotReply(3);

            Assert.Equal(TicTacToeStatus.InProgress, game.Status);
            Assert.Equal('X', game.Board[3]);
            Assert.Equal('O', game.Board[5]);
        }

        [Fact]
        public void TicTacToeGame_MidGameNoImmediateThreat_UsesMinimaxToPickOptimalMove()
        {
            var game = new TicTacToeGame(Guid.NewGuid())
            {
                Board = "OXO......"
            };

            game.ApplyHumanMoveAndBotReply(3);

            Assert.Equal(TicTacToeStatus.InProgress, game.Status);
            Assert.Equal('O', game.Board[4]);
            Assert.Equal(3, game.Board.Count(c => c == 'O'));
            Assert.Equal(2, game.Board.Count(c => c == 'X'));
        }

        [Fact]
        public void TicTacToeGame_BotPlaysFinalCellIntoDraw_SetsDrawStatusAndRefundPayout()
        {
            var game = new TicTacToeGame(Guid.NewGuid())
            {
                Board = "XOXXOOO.."
            };

            game.ApplyHumanMoveAndBotReply(7);

            Assert.Equal(TicTacToeStatus.Draw, game.Status);
            Assert.Equal("XOXXOOOXO", game.Board);
            Assert.Equal(TicTacToeGame.DrawPayout, game.GetPayoutPoints());
            Assert.NotNull(game.CompletedAtUtc);
        }

        [Fact]
        public async Task TicTacToeService_GetActiveGameAsync_HandlesMissingUserNoneAndActiveGame()
        {
            var gameRepo = new Mock<ITicTacToeRepository>();
            var userRepo = new Mock<IUserRepository>();
            var uow = new Mock<IUnitOfWork>();
            var sut = new TicTacToeService(gameRepo.Object, userRepo.Object, uow.Object);

            userRepo.Setup(r => r.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((User?)null);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                sut.GetActiveGameAsync(Guid.NewGuid()));

            var user = new User("alice", "hash", 85);
            userRepo.Setup(r => r.FindByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);
            gameRepo.Setup(r => r.GetActiveByUserIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync((TicTacToeGame?)null);

            Assert.Null(await sut.GetActiveGameAsync(user.Id));

            var active = new TicTacToeGame(user.Id);
            gameRepo.Setup(r => r.GetActiveByUserIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(active);

            var dto = await sut.GetActiveGameAsync(user.Id);

            Assert.NotNull(dto);
            Assert.Equal(active.Id, dto!.GameId);
            Assert.Equal(active.Board, dto.Board);
            Assert.Equal(TicTacToeStatus.InProgress, dto.Status);
            Assert.Equal(30, dto.BetAmount);
            Assert.Equal(0, dto.PayoutPoints);
            Assert.Equal(85, dto.RemainingPointsBalance);
            Assert.Equal(active.CreatedAtUtc, dto.CreatedAtUtc);
            Assert.Null(dto.CompletedAtUtc);
        }

        [Fact]
        public async Task TicTacToeService_MakeMoveAsync_HandlesMissingEntitiesLossAndDraw()
        {
            var gameRepo = new Mock<ITicTacToeRepository>();
            var userRepo = new Mock<IUserRepository>();
            var uow = new Mock<IUnitOfWork>();
            var sut = new TicTacToeService(gameRepo.Object, userRepo.Object, uow.Object);

            userRepo.Setup(r => r.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((User?)null);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                sut.MakeMoveAsync(Guid.NewGuid(), Guid.NewGuid(), 0));

            var user = new User("alice", "hash", 70);
            userRepo.Setup(r => r.FindByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);
            gameRepo.Setup(r => r.GetByIdForUserAsync(It.IsAny<Guid>(), user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync((TicTacToeGame?)null);
            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                sut.MakeMoveAsync(user.Id, Guid.NewGuid(), 0));

            var losingGame = new TicTacToeGame(user.Id) { Board = "OO.XX...." };
            gameRepo.Setup(r => r.GetByIdForUserAsync(losingGame.Id, user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(losingGame);

            var lossDto = await sut.MakeMoveAsync(user.Id, losingGame.Id, 6);
            Assert.Equal(TicTacToeStatus.Lost, lossDto.Status);
            Assert.Equal(0, lossDto.PayoutPoints);
            Assert.Equal(70, user.PointsBalance);
            Assert.NotNull(lossDto.CompletedAtUtc);

            var drawGame = new TicTacToeGame(user.Id) { Board = "XOXOX.OXO" };
            gameRepo.Setup(r => r.GetByIdForUserAsync(drawGame.Id, user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(drawGame);

            var drawDto = await sut.MakeMoveAsync(user.Id, drawGame.Id, 5);
            Assert.Equal(TicTacToeStatus.Draw, drawDto.Status);
            Assert.Equal(30, drawDto.PayoutPoints);
            Assert.Equal(100, user.PointsBalance);
            Assert.Equal(100, drawDto.RemainingPointsBalance);
            uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
        }

        [Fact]
        public async Task UsersController_RemainingErrorBranches_ReturnExpectedStatusCodes()
        {
            var userService = new Mock<IUserService>(MockBehavior.Strict);
            var pollService = new Mock<IPollService>(MockBehavior.Strict);
            var userId = Guid.NewGuid();
            var controller = new UsersController(userService.Object, pollService.Object)
            {
                ControllerContext = ControllersAndFiltersTests.CreateControllerContext(userId, "alice")
            };

            userService.Setup(s => s.RegisterAsync("alice", "Secret123"))
                .ThrowsAsync(new InvalidOperationException("Username is already taken."));
            var dupReg = Assert.IsType<BadRequestObjectResult>(
                await controller.Register(new RegisterDto { Username = "alice", Password = "Secret123" }));
            Assert.Equal("Username is already taken.", ToJson(dupReg.Value).GetProperty("error").GetString());

            userService.Setup(s => s.LoginAsync("alice", "wrong"))
                .ThrowsAsync(new UnauthorizedAccessException("Invalid username or password."));
            var badLogin = Assert.IsType<UnauthorizedObjectResult>(
                await controller.Login(new LoginDto { Username = "alice", Password = "wrong" }));
            Assert.Equal("Invalid username or password.", ToJson(badLogin.Value).GetProperty("error").GetString());

            userService.Setup(s => s.FollowUserAsync(userId, userId))
                .ThrowsAsync(new InvalidOperationException("You cannot follow yourself."));
            var selfFollow = Assert.IsType<BadRequestObjectResult>(await controller.FollowUser(userId));
            Assert.Equal("You cannot follow yourself.", ToJson(selfFollow.Value).GetProperty("error").GetString());

            userService.Setup(s => s.BuyCosmeticAsync(userId, "gold_name"))
                .ReturnsAsync(OperationResult<User>.Failure("Insufficient points balance."));
            var buyFailure = Assert.IsType<BadRequestObjectResult>(await controller.BuyCosmetic("gold_name"));
            Assert.Equal("Insufficient points balance.", ToJson(buyFailure.Value).GetProperty("error").GetString());

            userService.Setup(s => s.BuyCosmeticAsync(userId, "bad_arg"))
                .ThrowsAsync(new ArgumentException("Invalid item."));
            var buyArgEx = Assert.IsType<BadRequestObjectResult>(await controller.BuyCosmetic("bad_arg"));
            Assert.Equal("Invalid item.", ToJson(buyArgEx.Value).GetProperty("error").GetString());

            userService.VerifyAll();
        }

        [Fact]
        public async Task UserService_UncoveredMethodsAndIdempotency_BehaveAsExpected()
        {
            var userRepo = new Mock<IUserRepository>();
            var pollRepo = new Mock<IPollRepository>();
            var uow = new Mock<IUnitOfWork>();
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Key"] = "unit_test_jwt_secret_key_with_sufficient_length_12345!"
                })
                .Build();
            var sut = new UserService(userRepo.Object, pollRepo.Object, config, uow.Object);

            var alice = new User("alice", BCrypt.Net.BCrypt.HashPassword("Secret123"), 100);
            var bob = new User("bob", "hash", 120);
            alice.Following.Add(new UserFollow { FollowerId = alice.Id, FollowedId = bob.Id });

            userRepo.Setup(r => r.FindByUsernameAsync("alice")).ReturnsAsync(alice);
            userRepo.Setup(r => r.FindByUsernameAsync("missing")).ReturnsAsync((User?)null);
            userRepo.Setup(r => r.FindByIdAsync(alice.Id, It.IsAny<CancellationToken>())).ReturnsAsync(alice);
            userRepo.Setup(r => r.FindByIdAsync(bob.Id, It.IsAny<CancellationToken>())).ReturnsAsync(bob);
            userRepo.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<User> { alice, bob });

            Assert.Same(alice, await sut.GetUserAsync("alice"));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.LoginAsync("missing", "Secret123"));

            await sut.FollowUserAsync(alice.Id, bob.Id);
            Assert.Single(alice.Following);
            uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);

            await sut.UnfollowUserAsync(bob.Id, alice.Id);
            uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);

            await sut.SaveStateAsync();
            uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);

            var emptyClosedPoll = new Poll
            {
                Question = "No votes",
                ClosingTime = DateTime.UtcNow.AddMinutes(-30),
                Options = new List<PollOption> { new("A") { Position = 0 }, new("B") { Position = 1 } }
            };
            var wonPoll = new Poll
            {
                Question = "Won",
                ClosingTime = DateTime.UtcNow.AddMinutes(-20),
                Options = new List<PollOption> { new("A") { Position = 0 }, new("B") { Position = 1 } }
            };
            wonPoll.Votes.Add(new Vote(bob.Id, new List<int> { 0 }, 10));
            var lostPoll = new Poll
            {
                Question = "Lost",
                ClosingTime = DateTime.UtcNow.AddMinutes(-10),
                Options = new List<PollOption> { new("A") { Position = 0 }, new("B") { Position = 1 } }
            };
            lostPoll.Votes.Add(new Vote(bob.Id, new List<int> { 0 }, 10));
            lostPoll.Votes.Add(new Vote(alice.Id, new List<int> { 1 }, 10));
            lostPoll.Votes.Add(new Vote(Guid.NewGuid(), new List<int> { 1 }, 10));

            pollRepo.Setup(r => r.GetClosedPollsAsync())
                .ReturnsAsync(new List<Poll> { emptyClosedPoll, wonPoll, lostPoll });

            var allProfiles = (await sut.GetAllUserProfilesAsync()).ToList();
            Assert.Equal(2, allProfiles.Count);

            var followingProfiles = (await sut.GetFollowingProfilesAsync(alice.Id)).ToList();
            Assert.Single(followingProfiles);
            Assert.Equal("bob", followingProfiles[0].Username);
            Assert.Equal(1, followingProfiles[0].CorrectPredictions);
            Assert.Equal(2, followingProfiles[0].TotalResolvedVotes);
            Assert.Equal(50.0, followingProfiles[0].AccuracyRate);

            var unresolvedPoll = new Poll
            {
                Question = "Still open",
                Category = "Fun",
                IsResolved = false,
                ClosingTime = DateTime.UtcNow.AddHours(1),
                Options = new List<PollOption> { new("Yes") { Position = 0 } }
            };
            unresolvedPoll.Votes.Add(new Vote(bob.Id, new List<int> { 0 }, 5));

            var resolvedWithUnfollowed = new Poll
            {
                Question = "Resolved",
                Category = "Tech",
                IsResolved = true,
                ClosingTime = DateTime.UtcNow.AddMinutes(-5),
                Options = new List<PollOption> { new("Opt0") { Position = 0 }, new("Opt1") { Position = 1 } }
            };
            resolvedWithUnfollowed.Votes.Add(new Vote(alice.Id, new List<int> { 0 }, 5));
            resolvedWithUnfollowed.Votes.Add(new Vote(bob.Id, new List<int> { 1 }, 5));

            pollRepo.Setup(r => r.GetAllAsync(It.IsAny<string?>()))
                .ReturnsAsync(new List<Poll> { unresolvedPoll, resolvedWithUnfollowed });

            var followingVotes = (await sut.GetFollowingVotesAsync(alice.Id)).ToList();
            Assert.Single(followingVotes);
            Assert.Equal("bob", followingVotes[0].Username);
            Assert.Equal(resolvedWithUnfollowed.Id, followingVotes[0].PollId);
            Assert.Equal("Resolved", followingVotes[0].Question);
            Assert.Equal("Tech", followingVotes[0].Category);
            Assert.Equal(new List<string> { "Opt1" }, followingVotes[0].Selections);
            Assert.True(followingVotes[0].WasCorrect);
            Assert.Equal(resolvedWithUnfollowed.ClosingTime, followingVotes[0].PollClosedAt);
        }

        [Fact]
        public async Task PollService_CastVoteMissingEntitiesAndResolveWhenNoneClosed()
        {
            var pollRepo = new Mock<IPollRepository>();
            var userRepo = new Mock<IUserRepository>();
            var notifRepo = new Mock<INotificationRepository>();
            var uow = new Mock<IUnitOfWork>();
            var sut = new PollService(pollRepo.Object, userRepo.Object, notifRepo.Object, uow.Object);

            var voteDto = new VoteDto { OptionIndices = new List<int> { 0 }, BettedPoints = 10 };

            pollRepo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Poll?)null);
            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                sut.CastVoteAsync(Guid.NewGuid(), Guid.NewGuid(), voteDto));

            var poll = new Poll
            {
                ClosingTime = DateTime.UtcNow.AddHours(1),
                Options = new List<PollOption> { new("A") { Position = 0 } }
            };
            pollRepo.Setup(r => r.GetByIdAsync(poll.Id)).ReturnsAsync(poll);
            userRepo.Setup(r => r.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((User?)null);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                sut.CastVoteAsync(poll.Id, Guid.NewGuid(), voteDto));

            userRepo.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<User>());
            pollRepo.Setup(r => r.GetUnresolvedClosedPollsAsync()).ReturnsAsync(new List<Poll>());

            await sut.ResolveClosedPollsAsync();

            notifRepo.Verify(n => n.Add(It.IsAny<Notification>()), Times.Never);
            uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task PollService_GetFeedForUserAsync_CoversResolvedPollDtoClosedBoostAndUnknownUsername()
        {
            var pollRepo = new Mock<IPollRepository>();
            var userRepo = new Mock<IUserRepository>();
            var notifRepo = new Mock<INotificationRepository>();
            var uow = new Mock<IUnitOfWork>();
            var sut = new PollService(pollRepo.Object, userRepo.Object, notifRepo.Object, uow.Object);

            var alice = new User("alice", "hash", 100);
            var closedBoostedResolved = new Poll
            {
                CreatorId = alice.Id,
                Question = "Closed Boosted",
                Category = "Sport",
                IsBoosted = true,
                IsResolved = true,
                ClosingTime = DateTime.UtcNow.AddMinutes(-15),
                Tags = new List<PollTag> { new() { Value = "zeta" }, new() { Value = "alpha" } },
                Options = new List<PollOption> { new("Second") { Position = 1 }, new("First") { Position = 0 } },
                Comments = new List<Comment> { new(alice.Id, "alice", "Great poll!") },
                Votes = new List<Vote> { new(alice.Id, new List<int> { 0 }, 20) { IsEarlyBird = true } }
            };
            var activeRegular = new Poll
            {
                CreatorId = alice.Id,
                Question = "Active Regular",
                Category = "Tech",
                IsBoosted = false,
                ClosingTime = DateTime.UtcNow.AddHours(1),
                Options = new List<PollOption> { new("Yes") { Position = 0 }, new("No") { Position = 1 } }
            };

            userRepo.Setup(r => r.FindByUsernameAsync("alice")).ReturnsAsync(alice);
            pollRepo.Setup(r => r.GetAllAsync(null))
                .ReturnsAsync(new List<Poll> { closedBoostedResolved, activeRegular });

            var feed = (await sut.GetFeedForUserAsync("alice")).ToList();

            Assert.Equal("Active Regular", feed[0].Question);
            var resolvedDto = feed[1];
            Assert.Equal(closedBoostedResolved.Id, resolvedDto.Id);
            Assert.Equal(alice.Id, resolvedDto.CreatorId);
            Assert.Equal("Sport", resolvedDto.Category);
            Assert.Equal(new List<string> { "alpha", "zeta" }, resolvedDto.Tags);
            Assert.Equal(new List<string> { "First", "Second" }, resolvedDto.Options);
            Assert.Equal(closedBoostedResolved.ClosingTime, resolvedDto.ClosingTime);
            Assert.Equal(closedBoostedResolved.CreatedAt, resolvedDto.CreatedAt);
            Assert.False(resolvedDto.IsDailyChallenge);
            Assert.True(resolvedDto.IsBoosted);
            Assert.True(resolvedDto.IsResolved);
            Assert.Equal(new List<int> { 0 }, resolvedDto.WinningOptions);
            Assert.Equal(new List<int> { 1, 0 }, resolvedDto.OptionVoteCounts);
            Assert.Equal(1, resolvedDto.TotalVotesCount);

            var commentDto = Assert.Single(resolvedDto.Comments);
            Assert.Equal("alice", commentDto.AuthorName);
            Assert.Equal("Great poll!", commentDto.Content);
            Assert.Equal(closedBoostedResolved.Comments[0].CreatedAt, commentDto.CreatedAt);

            var userVoteDto = Assert.Single(resolvedDto.Votes);
            Assert.Equal(new List<int> { 0 }, userVoteDto.OptionIndices);
            Assert.Equal(20, userVoteDto.BettedPoints);
            Assert.True(userVoteDto.IsEarlyBird);

            userRepo.Setup(r => r.FindByUsernameAsync("ghost_user")).ReturnsAsync((User?)null);
            var ghostFeed = (await sut.GetFeedForUserAsync("ghost_user")).ToList();
            Assert.Equal(2, ghostFeed.Count);
            Assert.Empty(ghostFeed[1].Votes);
        }

        [Fact]
        public void PollDomain_BoostNonPositiveCostNegativeOptionTiesAndMultipleWinningVotes()
        {
            var user = new User("alice", "hash", 100);
            var openPoll = new Poll
            {
                ClosingTime = DateTime.UtcNow.AddHours(1),
                Options = new List<PollOption> { new("A") { Position = 0 }, new("B") { Position = 1 } }
            };

            Assert.Throws<ArgumentOutOfRangeException>(() => openPoll.Boost(user, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => openPoll.Boost(user, -10));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                openPoll.CastVote(user, new Vote(user.Id, new List<int> { -1 }, 0)));
            Assert.True(openPoll.CompareTo(null) > 0);

            var emptyClosed = new Poll
            {
                ClosingTime = DateTime.UtcNow.AddMinutes(-1),
                Options = new List<PollOption> { new("A") { Position = 0 }, new("B") { Position = 1 } }
            };
            Assert.Empty(emptyClosed.Resolve());
            Assert.True(emptyClosed.IsResolved);
            Assert.Empty(emptyClosed.GetWinningOptions());

            var bob = new User("bob", "hash", 100);
            var tiedPoll = new Poll
            {
                ClosingTime = DateTime.UtcNow.AddMinutes(-1),
                Options = new List<PollOption> { new("A") { Position = 0 }, new("B") { Position = 1 } }
            };
            tiedPoll.Votes.Add(new Vote(user.Id, new List<int> { 0 }, 10));
            tiedPoll.Votes.Add(new Vote(user.Id, new List<int> { 0 }, 15));
            tiedPoll.Votes.Add(new Vote(bob.Id, new List<int> { 1 }, 20));
            tiedPoll.Votes.Add(new Vote(Guid.NewGuid(), new List<int> { 1 }, 0));

            var payouts = tiedPoll.Resolve();

            Assert.Equal(50, payouts[user.Id]);
            Assert.Equal(40, payouts[bob.Id]);
        }
    }
}
