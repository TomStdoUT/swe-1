using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Moq;
using PollSystem.Controllers;
using PollSystem.Models.Common;
using PollSystem.Models.DTOs;
using PollSystem.Models.Entities;
using PollSystem.Services.Interfaces;

namespace PollSystem.Tests.Unit
{
    public class ControllersHappyPathTests
    {
        private static JsonElement ToJson(object? value) =>
            JsonSerializer.SerializeToElement(value);

        [Fact]
        public async Task DailyRouletteController_HappyPaths_ReturnOkWithPayloads()
        {
            var service = new Mock<IDailyRouletteService>(MockBehavior.Strict);
            var userId = Guid.NewGuid();
            var next = DateTime.UtcNow.AddHours(24);
            var statusDto = new DailyRouletteStatusDto(true, null, null, new[] { 10, 100 });
            var spinDto = new DailyRouletteSpinResultDto(100, 1, 200, next);

            service.Setup(s => s.GetStatusAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(statusDto);
            service.Setup(s => s.SpinAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(spinDto);

            var controller = new DailyRouletteController(service.Object)
            {
                ControllerContext = ControllersAndFiltersTests.CreateControllerContext(userId, "alice")
            };

            var statusOk = Assert.IsType<OkObjectResult>(await controller.GetStatus(CancellationToken.None));
            Assert.Same(statusDto, statusOk.Value);

            var spinOk = Assert.IsType<OkObjectResult>(await controller.Spin(CancellationToken.None));
            Assert.Same(spinDto, spinOk.Value);

            service.VerifyAll();
        }

        [Fact]
        public async Task PollsController_HappyPathsAndDeleteBranches_ReturnExpectedResults()
        {
            var pollService = new Mock<IPollService>(MockBehavior.Strict);
            var userService = new Mock<IUserService>(MockBehavior.Strict);
            var userId = Guid.NewGuid();
            var pollId = Guid.NewGuid();

            var feed = new List<PollFeedDto>();
            var createDto = new PollCreateDto
            {
                Question = "Q?",
                Category = "Fun",
                Tags = new() { "t" },
                Options = new() { "A", "B" },
                DurationSeconds = 120
            };
            var voteDto = new VoteDto { OptionIndices = new() { 0 }, BettedPoints = 25 };
            var expectedComment = new Comment(userId, "alice", "Nice");
            var boostedPoll = new Poll { Id = pollId, IsBoosted = true };

            pollService.Setup(s => s.GetFeedForUserAsync("alice", "tech")).ReturnsAsync(feed);
            pollService.Setup(s => s.CreatePollAsync(userId, createDto)).ReturnsAsync(new Poll { Id = pollId });
            userService.Setup(s => s.GetUserProfileAsync(userId))
                .ReturnsAsync(new UserProfileDto(userId, "alice", 70, 0, 0, null, 0, 0, new()));
            pollService.Setup(s => s.CastVoteAsync(pollId, userId, voteDto)).ReturnsAsync((75, true));
            pollService.Setup(s => s.AddCommentAsync(pollId, userId, "alice", "Nice")).ReturnsAsync(expectedComment);
            pollService.Setup(s => s.BoostPollAsync(pollId, userId))
                .ReturnsAsync(OperationResult<Poll>.Success(boostedPoll));
            pollService.Setup(s => s.DeletePollAsync(pollId, userId)).Returns(Task.CompletedTask);

            var controller = new PollsController(pollService.Object, userService.Object)
            {
                ControllerContext = ControllersAndFiltersTests.CreateControllerContext(userId, "alice")
            };

            var feedOk = Assert.IsType<OkObjectResult>(await controller.GetAllPolls("tech"));
            Assert.Same(feed, feedOk.Value);

            var createOk = Assert.IsType<OkObjectResult>(await controller.CreatePoll(createDto));
            var createPayload = ToJson(createOk.Value);
            Assert.Equal("Poll created successfully!", createPayload.GetProperty("message").GetString());
            Assert.Equal(70, createPayload.GetProperty("remainingPoints").GetInt32());

            var voteOk = Assert.IsType<OkObjectResult>(await controller.Vote(pollId, voteDto));
            var votePayload = ToJson(voteOk.Value);
            Assert.Equal(75, votePayload.GetProperty("remainingPoints").GetInt32());
            Assert.True(votePayload.GetProperty("isEarlyBird").GetBoolean());

            var commentOk = Assert.IsType<OkObjectResult>(await controller.AddComment(pollId, new CommentCreateDto { Content = "  Nice  " }));
            Assert.Same(expectedComment, commentOk.Value);

            var boostOk = Assert.IsType<OkObjectResult>(await controller.BoostPoll(pollId));
            var boostPayload = ToJson(boostOk.Value);
            Assert.Equal(pollId, boostPayload.GetProperty("pollId").GetGuid());
            Assert.True(boostPayload.GetProperty("isBoosted").GetBoolean());

            var deleteOk = Assert.IsType<OkObjectResult>(await controller.DeletePoll(pollId));
            Assert.Equal("Poll deleted successfully.", ToJson(deleteOk.Value).GetProperty("message").GetString());

            pollService.Setup(s => s.DeletePollAsync(pollId, userId)).ThrowsAsync(new UnauthorizedAccessException());
            Assert.IsType<ForbidResult>(await controller.DeletePoll(pollId));

            pollService.Setup(s => s.DeletePollAsync(pollId, userId)).ThrowsAsync(new KeyNotFoundException());
            Assert.IsType<NotFoundObjectResult>(await controller.DeletePoll(pollId));

            pollService.VerifyAll();
            userService.VerifyAll();
        }

        [Fact]
        public async Task TicTacToeController_ClaimsErrorBranchesAndHappyPaths_ReturnExpectedResults()
        {
            var service = new Mock<ITicTacToeService>(MockBehavior.Strict);
            var userId = Guid.NewGuid();
            var gameId = Guid.NewGuid();
            var dto = new TicTacToeGameDto(gameId, "O........", TicTacToeStatus.InProgress, 30, 0, 70, DateTime.UtcNow, null);

            var controller = new TicTacToeController(service.Object)
            {
                ControllerContext = ControllersAndFiltersTests.CreateControllerContext()
            };
            Assert.IsType<UnauthorizedResult>(await controller.GetActiveGame(CancellationToken.None));
            Assert.IsType<UnauthorizedResult>(await controller.StartGame(CancellationToken.None));
            Assert.IsType<UnauthorizedResult>(await controller.MakeMove(gameId, new TicTacToeMoveRequestDto(4), CancellationToken.None));

            controller.ControllerContext = ControllersAndFiltersTests.CreateControllerContext(userId, "alice");

            service.Setup(s => s.GetActiveGameAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(dto);
            var activeOk = Assert.IsType<OkObjectResult>(await controller.GetActiveGame(CancellationToken.None));
            Assert.Same(dto, activeOk.Value);

            service.Setup(s => s.GetActiveGameAsync(userId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new UnauthorizedAccessException("Missing user"));
            Assert.IsType<UnauthorizedObjectResult>(await controller.GetActiveGame(CancellationToken.None));

            service.Setup(s => s.StartGameAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(dto);
            var startOk = Assert.IsType<OkObjectResult>(await controller.StartGame(CancellationToken.None));
            Assert.Same(dto, startOk.Value);

            service.Setup(s => s.StartGameAsync(userId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new UnauthorizedAccessException("Missing user"));
            Assert.IsType<UnauthorizedObjectResult>(await controller.StartGame(CancellationToken.None));

            service.Setup(s => s.StartGameAsync(userId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Active game exists"));
            Assert.IsType<BadRequestObjectResult>(await controller.StartGame(CancellationToken.None));

            service.Setup(s => s.MakeMoveAsync(userId, gameId, 4, It.IsAny<CancellationToken>())).ReturnsAsync(dto);
            var moveOk = Assert.IsType<OkObjectResult>(await controller.MakeMove(gameId, new TicTacToeMoveRequestDto(4), CancellationToken.None));
            Assert.Same(dto, moveOk.Value);

            service.Setup(s => s.MakeMoveAsync(userId, gameId, 4, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new UnauthorizedAccessException("Missing user"));
            Assert.IsType<UnauthorizedObjectResult>(await controller.MakeMove(gameId, new TicTacToeMoveRequestDto(4), CancellationToken.None));

            service.Setup(s => s.MakeMoveAsync(userId, gameId, 4, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new KeyNotFoundException("Game missing"));
            Assert.IsType<NotFoundObjectResult>(await controller.MakeMove(gameId, new TicTacToeMoveRequestDto(4), CancellationToken.None));

            service.Setup(s => s.MakeMoveAsync(userId, gameId, 4, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Cell taken"));
            Assert.IsType<BadRequestObjectResult>(await controller.MakeMove(gameId, new TicTacToeMoveRequestDto(4), CancellationToken.None));

            service.Setup(s => s.MakeMoveAsync(userId, gameId, 4, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new ArgumentOutOfRangeException(nameof(gameId)));
            Assert.IsType<BadRequestObjectResult>(await controller.MakeMove(gameId, new TicTacToeMoveRequestDto(4), CancellationToken.None));

            controller.ModelState.AddModelError("CellIndex", "Out of range");
            Assert.IsType<BadRequestObjectResult>(await controller.MakeMove(gameId, new TicTacToeMoveRequestDto(99), CancellationToken.None));
        }

        [Fact]
        public async Task UsersController_HappyPaths_ReturnOkAndNoContentWithPayloads()
        {
            var userService = new Mock<IUserService>(MockBehavior.Strict);
            var pollService = new Mock<IPollService>(MockBehavior.Strict);
            var userId = Guid.NewGuid();
            var targetId = Guid.NewGuid();
            var user = new User("alice", "hash", 80) { Id = userId };
            user.Cosmetics.Add(new UserCosmetic { UserId = userId, Name = "gold_name" });
            var profile = new UserProfileDto(userId, "alice", 80, 0, 0, null, 0, 0, new() { "gold_name" });
            var profiles = new[] { profile };
            var votes = Array.Empty<FollowingVoteDto>();

            userService.Setup(s => s.RegisterAsync("alice", "Secret123")).ReturnsAsync((user, "jwt"));
            userService.Setup(s => s.LoginAsync("alice", "Secret123")).ReturnsAsync((user, "jwt"));
            userService.Setup(s => s.GetUserProfileAsync(userId)).ReturnsAsync(profile);
            userService.Setup(s => s.GetAllUserProfilesAsync()).ReturnsAsync(profiles);
            userService.Setup(s => s.FollowUserAsync(userId, targetId)).Returns(Task.CompletedTask);
            userService.Setup(s => s.UnfollowUserAsync(userId, targetId)).Returns(Task.CompletedTask);
            userService.Setup(s => s.BuyCosmeticAsync(userId, "gold_name"))
                .ReturnsAsync(OperationResult<User>.Success(user));
            userService.Setup(s => s.GetFollowingProfilesAsync(userId)).ReturnsAsync(profiles);
            userService.Setup(s => s.GetFollowingVotesAsync(userId)).ReturnsAsync(votes);

            var controller = new UsersController(userService.Object, pollService.Object)
            {
                ControllerContext = ControllersAndFiltersTests.CreateControllerContext(userId, "alice")
            };

            var regOk = Assert.IsType<OkObjectResult>(await controller.Register(new RegisterDto { Username = "alice", Password = "Secret123" }));
            Assert.Equal("jwt", ToJson(regOk.Value).GetProperty("Token").GetString());

            var loginOk = Assert.IsType<OkObjectResult>(await controller.Login(new LoginDto { Username = "alice", Password = "Secret123" }));
            Assert.Equal("jwt", ToJson(loginOk.Value).GetProperty("Token").GetString());

            Assert.Same(profile, Assert.IsType<OkObjectResult>(await controller.GetUser()).Value);
            Assert.Same(profiles, Assert.IsType<OkObjectResult>(await controller.GetProfiles()).Value);
            Assert.Same(profile, Assert.IsType<OkObjectResult>(await controller.GetProfile(userId)).Value);
            Assert.IsType<NoContentResult>(await controller.FollowUser(targetId));
            Assert.IsType<NoContentResult>(await controller.UnfollowUser(targetId));

            var buyOk = Assert.IsType<OkObjectResult>(await controller.BuyCosmetic("gold_name"));
            var buyPayload = ToJson(buyOk.Value);
            Assert.Equal(80, buyPayload.GetProperty("remainingPoints").GetInt32());
            Assert.Contains("gold_name", buyPayload.GetProperty("purchasedCosmetics").EnumerateArray().Select(e => e.GetString()));

            Assert.Same(profiles, Assert.IsType<OkObjectResult>(await controller.GetFollowing()).Value);
            Assert.Same(votes, Assert.IsType<OkObjectResult>(await controller.GetFollowingVotes()).Value);

            userService.VerifyAll();
        }
    }
}
