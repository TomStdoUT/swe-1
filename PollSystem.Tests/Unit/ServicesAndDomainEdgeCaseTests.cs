using Microsoft.Extensions.Configuration;
using Moq;
using PollSystem.Models.Entities;
using PollSystem.Models.Exceptions;
using PollSystem.Repositories.Interfaces;
using PollSystem.Services;

namespace PollSystem.Tests.Unit
{
    public class ServicesAndDomainEdgeCaseTests
    {
        [Fact]
        public void DailyRouletteSpin_InvalidArguments_ThrowExpectedExceptions()
        {
            Assert.Throws<ArgumentException>(() => new DailyRouletteSpin(Guid.Empty, 10, DateTime.UtcNow));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DailyRouletteSpin(Guid.NewGuid(), 0, DateTime.UtcNow));
        }

        [Fact]
        public void PollDomainException_Defaults_PreserveErrorCodeAndNullPollId()
        {
            var ex = new PollDomainException("boom");
            Assert.Equal("boom", ex.Message);
            Assert.Equal("POLL_DOMAIN_ERROR", ex.ErrorCode);
            Assert.Null(ex.PollId);
        }

        [Fact]
        public void Vote_OptionIndicesSetter_ReplacesSelectionsWithOrderedPositions()
        {
            var vote = new Vote(Guid.NewGuid(), new List<int> { 1, 0 }, 5);
            Assert.Equal(new List<int> { 1, 0 }, vote.OptionIndices);

            vote.OptionIndices = new List<int> { 2 };
            Assert.Single(vote.Selections);
            Assert.Equal(0, vote.Selections[0].Position);
            Assert.Equal(2, vote.Selections[0].OptionIndex);
        }

        [Fact]
        public async Task PollService_AddCommentAndFeedAnonymousUser_HandleBranches()
        {
            var pollRepo = new Mock<IPollRepository>();
            var userRepo = new Mock<IUserRepository>();
            var notifRepo = new Mock<INotificationRepository>();
            var uow = new Mock<IUnitOfWork>();
            var sut = new PollService(pollRepo.Object, userRepo.Object, notifRepo.Object, uow.Object);

            pollRepo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Poll?)null);
            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                sut.AddCommentAsync(Guid.NewGuid(), Guid.NewGuid(), "alice", "hi"));

            var poll = new Poll
            {
                Question = "Q",
                Category = "Fun",
                ClosingTime = DateTime.UtcNow.AddHours(1),
                Options = new List<PollOption> { new("A") { Position = 0 } }
            };
            pollRepo.Setup(r => r.GetByIdAsync(poll.Id)).ReturnsAsync(poll);

            var comment = await sut.AddCommentAsync(poll.Id, Guid.NewGuid(), "alice", "hello");
            Assert.Equal("hello", comment.Content);
            pollRepo.Verify(r => r.AddComment(comment), Times.Once);

            userRepo.Setup(r => r.FindByUsernameAsync(null)).ReturnsAsync((User?)null);
            pollRepo.Setup(r => r.GetAllAsync(null)).ReturnsAsync(new List<Poll> { poll });
            var feed = (await sut.GetFeedForUserAsync(null)).ToList();
            Assert.Single(feed);
        }

        [Fact]
        public async Task UserService_FollowUnfollowAndMissingUserBranches_ThrowOrReturnEmpty()
        {
            var userRepo = new Mock<IUserRepository>();
            var pollRepo = new Mock<IPollRepository>();
            var uow = new Mock<IUnitOfWork>();
            var config = new ConfigurationBuilder().Build();
            var sut = new UserService(userRepo.Object, pollRepo.Object, config, uow.Object);

            userRepo.Setup(r => r.FindByIdAsync(It.IsAny<Guid>())).ReturnsAsync((User?)null);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.FollowUserAsync(Guid.NewGuid(), Guid.NewGuid()));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.UnfollowUserAsync(Guid.NewGuid(), Guid.NewGuid()));
            Assert.Empty(await sut.GetFollowingProfilesAsync(Guid.NewGuid()));
            Assert.Empty(await sut.GetFollowingVotesAsync(Guid.NewGuid()));

            var follower = new User("alice", "hash");
            userRepo.Setup(r => r.FindByIdAsync(follower.Id)).ReturnsAsync(follower);
            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.FollowUserAsync(follower.Id, Guid.NewGuid()));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.UnfollowUserAsync(follower.Id, Guid.NewGuid()));
        }

        [Fact]
        public async Task DailyRouletteService_OneHourCooldownAndTwoSegments_Work()
        {
            var rouletteRepo = new Mock<IDailyRouletteRepository>();
            var userRepo = new Mock<IUserRepository>();
            var uow = new Mock<IUnitOfWork>();
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DailyRoulette:MinPoints"] = "10",
                    ["DailyRoulette:MaxPoints"] = "20",
                    ["DailyRoulette:SegmentCount"] = "2",
                    ["DailyRoulette:CooldownHours"] = "1"
                })
                .Build();

            var sut = new DailyRouletteService(rouletteRepo.Object, userRepo.Object, uow.Object, config);
            var user = new User("alice", "hash", 50);
            var recent = new DailyRouletteSpin(user.Id, 10, DateTime.UtcNow.AddMinutes(-10));

            userRepo.Setup(r => r.FindByIdAsync(user.Id)).ReturnsAsync(user);
            rouletteRepo.Setup(r => r.GetLatestByUserIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(recent);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.SpinAsync(user.Id));
            Assert.Contains("1 hour", ex.Message);
        }
    }
}
