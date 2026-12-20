using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Moq;
using PollSystem.Controllers;
using PollSystem.Filters;
using PollSystem.Models.Common;
using PollSystem.Models.DTOs;
using PollSystem.Models.Entities;
using PollSystem.Models.Exceptions;
using PollSystem.Services.Interfaces;

namespace PollSystem.Tests.Unit
{
    public class ControllersAndFiltersTests
    {
        internal static ControllerContext CreateControllerContext(Guid? userId = null, string? username = null)
        {
            var claims = new List<Claim>();
            if (userId.HasValue)
                claims.Add(new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()));
            if (username is not null)
                claims.Add(new Claim(ClaimTypes.Name, username));

            var identity = claims.Count > 0 ? new ClaimsIdentity(claims, "TestAuth") : new ClaimsIdentity();
            return new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            };
        }

        [Fact]
        public void PollDomainExceptionFilter_DomainException_ReturnsBadRequestPayloadAndMarksHandled()
        {
            var logger = new Mock<ILogger<PollDomainExceptionFilter>>();
            var filter = new PollDomainExceptionFilter(logger.Object);
            var pollId = Guid.NewGuid();
            var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
            var context = new ExceptionContext(actionContext, new List<IFilterMetadata>())
            {
                Exception = new PollDomainException("Cannot boost closed poll.", "POLL_CLOSED", pollId)
            };

            filter.OnException(context);

            Assert.True(context.ExceptionHandled);
            var badRequest = Assert.IsType<BadRequestObjectResult>(context.Result);
            var payload = JsonSerializer.SerializeToElement(badRequest.Value);
            Assert.Equal("Cannot boost closed poll.", payload.GetProperty("error").GetString());
            Assert.Equal("POLL_CLOSED", payload.GetProperty("errorCode").GetString());
            Assert.Equal(pollId, payload.GetProperty("pollId").GetGuid());
        }

        [Fact]
        public void PollDomainExceptionFilter_NonDomainException_LeavesUnhandled()
        {
            var logger = new Mock<ILogger<PollDomainExceptionFilter>>();
            var filter = new PollDomainExceptionFilter(logger.Object);
            var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
            var context = new ExceptionContext(actionContext, new List<IFilterMetadata>())
            {
                Exception = new InvalidOperationException("Unexpected failure")
            };

            filter.OnException(context);

            Assert.False(context.ExceptionHandled);
            Assert.Null(context.Result);
        }

        [Fact]
        public async Task DailyRouletteController_MissingClaimAndErrorPaths_ReturnExpectedResults()
        {
            var service = new Mock<IDailyRouletteService>();
            var controller = new DailyRouletteController(service.Object)
            {
                ControllerContext = CreateControllerContext()
            };

            Assert.IsType<UnauthorizedResult>(await controller.GetStatus(CancellationToken.None));
            Assert.IsType<UnauthorizedResult>(await controller.Spin(CancellationToken.None));

            var userId = Guid.NewGuid();
            controller.ControllerContext = CreateControllerContext(userId, "alice");

            service.Setup(s => s.GetStatusAsync(userId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new UnauthorizedAccessException("User not found."));
            Assert.IsType<UnauthorizedObjectResult>(await controller.GetStatus(CancellationToken.None));

            service.Setup(s => s.SpinAsync(userId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new UnauthorizedAccessException("User not found."));
            Assert.IsType<UnauthorizedObjectResult>(await controller.Spin(CancellationToken.None));

            service.Setup(s => s.SpinAsync(userId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Cooldown active."));
            Assert.IsType<BadRequestObjectResult>(await controller.Spin(CancellationToken.None));
        }

        [Fact]
        public async Task NotificationsController_MissingAndValidClaims_ReturnExpectedResults()
        {
            var service = new Mock<INotificationService>();
            var controller = new NotificationsController(service.Object)
            {
                ControllerContext = CreateControllerContext()
            };

            Assert.IsType<UnauthorizedResult>(await controller.GetNotifications());

            var userId = Guid.NewGuid();
            var notifications = new List<Notification> { new(userId, "Alert") };
            service.Setup(s => s.GetUserNotificationsAsync(userId)).ReturnsAsync(notifications);
            controller.ControllerContext = CreateControllerContext(userId, "alice");

            var okResult = Assert.IsType<OkObjectResult>(await controller.GetNotifications());
            Assert.Same(notifications, okResult.Value);
        }

        [Fact]
        public async Task PollsController_MissingClaimsAndErrorPaths_ReturnExpectedResults()
        {
            var pollService = new Mock<IPollService>();
            var userService = new Mock<IUserService>();
            var controller = new PollsController(pollService.Object, userService.Object)
            {
                ControllerContext = CreateControllerContext()
            };

            var pollId = Guid.NewGuid();
            var pollDto = new PollCreateDto
            {
                Question = "Q?",
                Category = "Fun",
                Tags = new List<string> { "t" },
                Options = new List<string> { "A", "B" },
                DurationSeconds = 120
            };
            var voteDto = new VoteDto { OptionIndices = new List<int> { 0 }, BettedPoints = 10 };

            Assert.IsType<UnauthorizedResult>(await controller.CreatePoll(pollDto));
            Assert.IsType<UnauthorizedResult>(await controller.Vote(pollId, voteDto));
            Assert.IsType<UnauthorizedResult>(await controller.DeletePoll(pollId));
            Assert.IsType<UnauthorizedResult>(await controller.AddComment(pollId, new CommentCreateDto { Content = "Hi" }));
            Assert.IsType<UnauthorizedResult>(await controller.BoostPoll(pollId));

            var userId = Guid.NewGuid();
            controller.ControllerContext = CreateControllerContext(userId, "alice");

            pollService.Setup(s => s.CreatePollAsync(userId, pollDto))
                .ThrowsAsync(new ArgumentException("Invalid duration."));
            Assert.IsType<BadRequestObjectResult>(await controller.CreatePoll(pollDto));

            pollService.Setup(s => s.CastVoteAsync(pollId, userId, voteDto))
                .ThrowsAsync(new KeyNotFoundException("Poll not found."));
            Assert.IsType<BadRequestObjectResult>(await controller.Vote(pollId, voteDto));

            pollService.Setup(s => s.CastVoteAsync(pollId, userId, voteDto))
                .ThrowsAsync(new PollDomainException("Insufficient points.", "INSUFFICIENT_POINTS", pollId));
            await Assert.ThrowsAsync<PollDomainException>(() => controller.Vote(pollId, voteDto));

            Assert.IsType<BadRequestObjectResult>(
                await controller.AddComment(pollId, new CommentCreateDto { Content = "   " }));

            pollService.Setup(s => s.AddCommentAsync(pollId, userId, "alice", "Hello"))
                .ThrowsAsync(new KeyNotFoundException("Poll not found."));
            Assert.IsType<NotFoundObjectResult>(
                await controller.AddComment(pollId, new CommentCreateDto { Content = "Hello" }));

            pollService.Setup(s => s.BoostPollAsync(pollId, userId))
                .ReturnsAsync(OperationResult<Poll>.Failure("Poll not found."));
            Assert.IsType<BadRequestObjectResult>(await controller.BoostPoll(pollId));
        }

        [Fact]
        public async Task UsersController_InvalidModelStateMissingClaimsAndExceptions_ReturnExpectedResults()
        {
            var userService = new Mock<IUserService>();
            var pollService = new Mock<IPollService>();
            var controller = new UsersController(userService.Object, pollService.Object)
            {
                ControllerContext = CreateControllerContext()
            };

            controller.ModelState.AddModelError("Username", "Required");
            Assert.IsType<BadRequestObjectResult>(await controller.Register(new RegisterDto()));
            Assert.IsType<BadRequestObjectResult>(await controller.Login(new LoginDto()));
            controller.ModelState.Clear();

            var targetId = Guid.NewGuid();
            Assert.IsType<UnauthorizedResult>(await controller.GetUser());
            Assert.IsType<UnauthorizedResult>(await controller.FollowUser(targetId));
            Assert.IsType<UnauthorizedResult>(await controller.UnfollowUser(targetId));
            Assert.IsType<UnauthorizedResult>(await controller.BuyCosmetic("gold_name"));
            Assert.IsType<UnauthorizedResult>(await controller.GetFollowing());
            Assert.IsType<UnauthorizedResult>(await controller.GetFollowingVotes());

            userService.Setup(s => s.GetUserProfileAsync(targetId)).ReturnsAsync((UserProfileDto?)null);
            Assert.IsType<NotFoundResult>(await controller.GetProfile(targetId));

            var userId = Guid.NewGuid();
            controller.ControllerContext = CreateControllerContext(userId, "alice");

            userService.Setup(s => s.GetUserProfileAsync(userId)).ReturnsAsync((UserProfileDto?)null);
            Assert.IsType<UnauthorizedResult>(await controller.GetUser());

            userService.Setup(s => s.FollowUserAsync(userId, targetId))
                .ThrowsAsync(new UnauthorizedAccessException());
            Assert.IsType<UnauthorizedResult>(await controller.FollowUser(targetId));

            userService.Setup(s => s.FollowUserAsync(userId, targetId))
                .ThrowsAsync(new KeyNotFoundException());
            Assert.IsType<NotFoundObjectResult>(await controller.FollowUser(targetId));

            userService.Setup(s => s.UnfollowUserAsync(userId, targetId))
                .ThrowsAsync(new UnauthorizedAccessException());
            Assert.IsType<UnauthorizedResult>(await controller.UnfollowUser(targetId));

            userService.Setup(s => s.UnfollowUserAsync(userId, targetId))
                .ThrowsAsync(new KeyNotFoundException());
            Assert.IsType<NotFoundObjectResult>(await controller.UnfollowUser(targetId));

            userService.Setup(s => s.BuyCosmeticAsync(userId, "gold_name"))
                .ThrowsAsync(new UnauthorizedAccessException("Not authorized"));
            Assert.IsType<UnauthorizedObjectResult>(await controller.BuyCosmetic("gold_name"));

            userService.Setup(s => s.BuyCosmeticAsync(userId, "gold_name"))
                .ThrowsAsync(new InvalidOperationException("Cannot buy"));
            Assert.IsType<BadRequestObjectResult>(await controller.BuyCosmetic("gold_name"));
        }
    }
}
