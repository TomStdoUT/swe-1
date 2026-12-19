using System.Security.Claims;
using Microsoft.AspNetCore.Http;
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
        private static ControllerContext CreateContext(Guid? userId = null, string? username = null)
        {
            var claims = new List<Claim>();
            if (userId.HasValue)
                claims.Add(new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()));
            if (username is not null)
                claims.Add(new Claim(ClaimTypes.Name, username));

            var identity = claims.Count > 0 ? new ClaimsIdentity(claims, "TestAuth") : new ClaimsIdentity();
            return new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        }

        [Fact]
        public async Task DailyRouletteController_HappyPaths_ReturnOk()
        {
            var service = new Mock<IDailyRouletteService>();
            var userId = Guid.NewGuid();
            var next = DateTime.UtcNow.AddHours(24);

            service.Setup(s => s.GetStatusAsync(userId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new DailyRouletteStatusDto(true, null, null, new[] { 10, 100 }));
            service.Setup(s => s.SpinAsync(userId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new DailyRouletteSpinResultDto(100, 1, 200, next));

            var controller = new DailyRouletteController(service.Object) { ControllerContext = CreateContext(userId, "alice") };

            Assert.IsType<OkObjectResult>(await controller.GetStatus(CancellationToken.None));
            Assert.IsType<OkObjectResult>(await controller.Spin(CancellationToken.None));
        }

        [Fact]
        public async Task PollsController_HappyPathsAndDeleteBranches_ReturnExpectedResults()
        {
            var pollService = new Mock<IPollService>();
            var userService = new Mock<IUserService>();
            var userId = Guid.NewGuid();
            var pollId = Guid.NewGuid();

            userService.Setup(s => s.GetUserProfileAsync(userId))
                .ReturnsAsync(new UserProfileDto(userId, "alice", 70, 0, 0, null, 0, 0, new()));
            pollService.Setup(s => s.CastVoteAsync(pollId, userId, It.IsAny<VoteDto>()))
                .ReturnsAsync((75, true));
            pollService.Setup(s => s.AddCommentAsync(pollId, userId, "alice", "Nice"))
                .ReturnsAsync(new Comment(userId, "alice", "Nice"));
            pollService.Setup(s => s.BoostPollAsync(pollId, userId))
                .ReturnsAsync(OperationResult<Poll>.Success(new Poll { Id = pollId, IsBoosted = true }));

            var controller = new PollsController(pollService.Object, userService.Object)
            {
                ControllerContext = CreateContext(userId, "alice")
            };

            Assert.IsType<OkObjectResult>(await controller.GetAllPolls("tech"));
            Assert.IsType<OkObjectResult>(await controller.CreatePoll(new PollCreateDto
            {
                Question = "Q?",
                Category = "Fun",
                Tags = new() { "t" },
                Options = new() { "A", "B" },
                DurationSeconds = 120
            }));
            Assert.IsType<OkObjectResult>(await controller.Vote(pollId, new VoteDto { OptionIndices = new() { 0 }, BettedPoints = 25 }));
            Assert.IsType<OkObjectResult>(await controller.AddComment(pollId, new CommentCreateDto { Content = "  Nice  " }));
            Assert.IsType<OkObjectResult>(await controller.BoostPoll(pollId));

            await controller.DeletePoll(pollId);
            pollService.Verify(s => s.DeletePollAsync(pollId, userId), Times.Once);

            pollService.Setup(s => s.DeletePollAsync(pollId, userId)).ThrowsAsync(new UnauthorizedAccessException());
            Assert.IsType<ForbidResult>(await controller.DeletePoll(pollId));

            pollService.Setup(s => s.DeletePollAsync(pollId, userId)).ThrowsAsync(new KeyNotFoundException());
            Assert.IsType<NotFoundObjectResult>(await controller.DeletePoll(pollId));
        }

        [Fact]
        public async Task TicTacToeController_ClaimsValidationAndHappyPaths_ReturnExpectedResults()
        {
            var service = new Mock<ITicTacToeService>();
            var userId = Guid.NewGuid();
            var gameId = Guid.NewGuid();
            var dto = new TicTacToeGameDto(gameId, "O........", TicTacToeStatus.InProgress, 30, 0, 70, DateTime.UtcNow, null);

            service.Setup(s => s.GetActiveGameAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(dto);
            service.Setup(s => s.StartGameAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(dto);
            service.Setup(s => s.MakeMoveAsync(userId, gameId, 4, It.IsAny<CancellationToken>())).ReturnsAsync(dto);

            var controller = new TicTacToeController(service.Object) { ControllerContext = CreateContext() };
            Assert.IsType<UnauthorizedResult>(await controller.GetActiveGame(CancellationToken.None));
            Assert.IsType<UnauthorizedResult>(await controller.StartGame(CancellationToken.None));
            Assert.IsType<UnauthorizedResult>(await controller.MakeMove(gameId, new TicTacToeMoveRequestDto(4), CancellationToken.None));

            controller.ControllerContext = CreateContext(userId, "alice");
            Assert.IsType<OkObjectResult>(await controller.GetActiveGame(CancellationToken.None));
            Assert.IsType<OkObjectResult>(await controller.StartGame(CancellationToken.None));
            Assert.IsType<OkObjectResult>(await controller.MakeMove(gameId, new TicTacToeMoveRequestDto(4), CancellationToken.None));

            controller.ModelState.AddModelError("CellIndex", "Out of range");
            Assert.IsType<BadRequestObjectResult>(await controller.MakeMove(gameId, new TicTacToeMoveRequestDto(99), CancellationToken.None));
        }

        [Fact]
        public async Task UsersController_HappyPaths_ReturnOkAndNoContent()
        {
            var userService = new Mock<IUserService>();
            var pollService = new Mock<IPollService>();
            var userId = Guid.NewGuid();
            var targetId = Guid.NewGuid();
            var user = new User("alice", "hash", 80) { Id = userId };
            var profile = new UserProfileDto(userId, "alice", 80, 0, 0, null, 0, 0, new());

            userService.Setup(s => s.RegisterAsync("alice", "Secret123")).ReturnsAsync((user, "jwt"));
            userService.Setup(s => s.LoginAsync("alice", "Secret123")).ReturnsAsync((user, "jwt"));
            userService.Setup(s => s.GetUserProfileAsync(userId)).ReturnsAsync(profile);
            userService.Setup(s => s.GetAllUserProfilesAsync()).ReturnsAsync(new[] { profile });
            userService.Setup(s => s.BuyCosmeticAsync(userId, "gold_name"))
                .ReturnsAsync(OperationResult<User>.Success(user));
            userService.Setup(s => s.GetFollowingProfilesAsync(userId)).ReturnsAsync(new[] { profile });
            userService.Setup(s => s.GetFollowingVotesAsync(userId)).ReturnsAsync(Array.Empty<FollowingVoteDto>());

            var controller = new UsersController(userService.Object, pollService.Object)
            {
                ControllerContext = CreateContext(userId, "alice")
            };

            Assert.IsType<OkObjectResult>(await controller.Register(new RegisterDto { Username = "alice", Password = "Secret123" }));
            Assert.IsType<OkObjectResult>(await controller.Login(new LoginDto { Username = "alice", Password = "Secret123" }));
            Assert.IsType<OkObjectResult>(await controller.GetUser());
            Assert.IsType<OkObjectResult>(await controller.GetProfiles());
            Assert.IsType<OkObjectResult>(await controller.GetProfile(userId));
            Assert.IsType<NoContentResult>(await controller.FollowUser(targetId));
            Assert.IsType<NoContentResult>(await controller.UnfollowUser(targetId));
            Assert.IsType<OkObjectResult>(await controller.BuyCosmetic("gold_name"));
            Assert.IsType<OkObjectResult>(await controller.GetFollowing());
            Assert.IsType<OkObjectResult>(await controller.GetFollowingVotes());
        }
    }
}