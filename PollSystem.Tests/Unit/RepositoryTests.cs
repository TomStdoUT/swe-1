using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PollSystem.Data;
using PollSystem.Models.Entities;
using PollSystem.Repositories;

namespace PollSystem.Tests.Unit
{
    public class RepositoryTests : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly AppDbContext _db;
        private readonly UnitOfWork _unitOfWork;

        public RepositoryTests()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(_connection)
                .Options;

            _db = new AppDbContext(options);
            _db.Database.Migrate();
            _unitOfWork = new UnitOfWork(_db);
        }

        [Fact]
        public async Task UserRepository_FindByUsernameIdCosmeticsAndGetAll_WorkAgainstSqlite()
        {
            var repo = new UserRepository(_db);
            var bob = new User("bob", "hash_b", 90);
            var alice = new User("alice", "hash_a", 120);
            bob.Following.Add(new UserFollow { FollowerId = bob.Id, FollowedId = alice.Id });

            repo.Add(bob);
            repo.Add(alice);
            Assert.True(await _unitOfWork.SaveChangesAsync() >= 2);

            repo.AddCosmetic(new UserCosmetic { UserId = alice.Id, Name = "gold_name" });
            await _unitOfWork.SaveChangesAsync();

            Assert.Null(await repo.FindByUsernameAsync(null));
            Assert.Null(await repo.FindByUsernameAsync("   "));

            var foundByName = await repo.FindByUsernameAsync("  ALICE  ");
            Assert.NotNull(foundByName);
            Assert.Equal(alice.Id, foundByName!.Id);
            Assert.Contains(foundByName.Cosmetics, c => c.Name == "gold_name");

            var foundById = await repo.FindByIdAsync(bob.Id);
            Assert.NotNull(foundById);
            Assert.Single(foundById!.Following);
            Assert.Equal(alice.Id, foundById.Following[0].FollowedId);

            var all = (await repo.GetAllAsync()).ToList();
            Assert.Equal(new[] { "alice", "bob" }, all.Select(u => u.Username).ToArray());
            Assert.Single(all[0].Followers);
        }

        [Fact]
        public async Task PollRepository_QueriesTagFilterVotesCommentsProjectionAndRemove_Work()
        {
            var userRepo = new UserRepository(_db);
            var pollRepo = new PollRepository(_db);

            var user = new User("alice", "hash", 100);
            userRepo.Add(user);

            var openTechPoll = new Poll
            {
                CreatorId = user.Id,
                Question = "Open Tech?",
                Category = "Technology",
                ClosingTime = DateTime.UtcNow.AddHours(1),
                IsDailyChallenge = true,
                Tags = new List<PollTag> { new() { Value = "Tech" } },
                Options = new List<PollOption> { new("Yes") { Position = 0 }, new("No") { Position = 1 } }
            };
            var closedUnresolved = new Poll
            {
                CreatorId = user.Id,
                Question = "Closed Unresolved?",
                Category = "Fun",
                ClosingTime = DateTime.UtcNow.AddMinutes(-10),
                IsResolved = false,
                Options = new List<PollOption> { new("A") { Position = 0 }, new("B") { Position = 1 } }
            };
            var closedResolved = new Poll
            {
                CreatorId = user.Id,
                Question = "Closed Resolved?",
                Category = "Fun",
                ClosingTime = DateTime.UtcNow.AddMinutes(-20),
                IsResolved = true,
                Options = new List<PollOption> { new("A") { Position = 0 }, new("B") { Position = 1 } }
            };

            pollRepo.Add(openTechPoll);
            pollRepo.Add(closedUnresolved);
            pollRepo.Add(closedResolved);
            await _unitOfWork.SaveChangesAsync();

            var vote = new Vote(user.Id, new List<int> { 0 }, 15) { PollId = closedUnresolved.Id };
            var comment = new Comment(user.Id, user.Username, "First!") { PollId = closedUnresolved.Id };
            pollRepo.AddVote(vote);
            pollRepo.AddComment(comment);
            await _unitOfWork.SaveChangesAsync();

            var filteredByTag = (await pollRepo.GetAllAsync("  #TECH  ")).ToList();
            Assert.Single(filteredByTag);
            Assert.Equal(openTechPoll.Id, filteredByTag[0].Id);

            var closed = (await pollRepo.GetClosedPollsAsync()).ToList();
            Assert.Equal(2, closed.Count);

            var unresolved = (await pollRepo.GetUnresolvedClosedPollsAsync()).ToList();
            Assert.Single(unresolved);
            Assert.Equal(closedUnresolved.Id, unresolved[0].Id);
            Assert.Single(unresolved[0].Votes);
            Assert.Equal(new List<int> { 0 }, unresolved[0].Votes[0].OptionIndices);

            var byId = await pollRepo.GetByIdAsync(closedUnresolved.Id);
            var byFind = await pollRepo.FindByIdAsync(closedUnresolved.Id);
            Assert.NotNull(byId);
            Assert.NotNull(byFind);
            Assert.Single(byId!.Comments);

            var dailyQuestions = await pollRepo.ProjectWhereAsync(p => p.IsDailyChallenge, p => p.Question);
            Assert.Equal(new[] { "Open Tech?" }, dailyQuestions);

            pollRepo.Remove(closedResolved);
            await _unitOfWork.SaveChangesAsync();
            Assert.Null(await pollRepo.FindByIdAsync(closedResolved.Id));
        }

        [Fact]
        public async Task NotificationRepository_GetByUserIdAndBaseFindRemove_Work()
        {
            var userRepo = new UserRepository(_db);
            var notifRepo = new NotificationRepository(_db);

            var alice = new User("alice", "hash");
            var bob = new User("bob", "hash");
            userRepo.Add(alice);
            userRepo.Add(bob);

            var older = new Notification(alice.Id, "Older", NotificationType.PollResult)
            {
                CreatedAt = DateTime.UtcNow.AddMinutes(-10)
            };
            var newer = new Notification(alice.Id, "Newer", NotificationType.PollResult)
            {
                CreatedAt = DateTime.UtcNow
            };
            var bobNotif = new Notification(bob.Id, "Bob alert", NotificationType.General);

            notifRepo.Add(older);
            notifRepo.Add(newer);
            notifRepo.Add(bobNotif);
            await _unitOfWork.SaveChangesAsync();

            var aliceNotifs = (await notifRepo.GetByUserIdAsync(alice.Id)).ToList();
            Assert.Equal(new[] { "Newer", "Older" }, aliceNotifs.Select(n => n.Content).ToArray());

            var fetched = await notifRepo.FindByIdAsync(bobNotif.Id);
            Assert.NotNull(fetched);
            Assert.Equal("Bob alert", fetched!.Content);

            notifRepo.Remove(fetched);
            await _unitOfWork.SaveChangesAsync();
            Assert.Null(await notifRepo.FindByIdAsync(bobNotif.Id));
        }

        [Fact]
        public async Task DailyRouletteRepository_GetLatestByUserIdAsync_ReturnsMostRecentSpin()
        {
            var userRepo = new UserRepository(_db);
            var rouletteRepo = new DailyRouletteRepository(_db);

            var user = new User("alice", "hash");
            userRepo.Add(user);

            var olderSpin = new DailyRouletteSpin(user.Id, 20, DateTime.UtcNow.AddHours(-30));
            var latestSpin = new DailyRouletteSpin(user.Id, 80, DateTime.UtcNow.AddHours(-1));
            rouletteRepo.Add(olderSpin);
            rouletteRepo.Add(latestSpin);
            await _unitOfWork.SaveChangesAsync();

            var result = await rouletteRepo.GetLatestByUserIdAsync(user.Id);
            Assert.NotNull(result);
            Assert.Equal(latestSpin.Id, result!.Id);
            Assert.Equal(80, result.AwardedPoints);
            Assert.Null(await rouletteRepo.GetLatestByUserIdAsync(Guid.NewGuid()));
        }

        [Fact]
        public async Task TicTacToeRepository_GetActiveAndOwnershipLookup_Work()
        {
            var userRepo = new UserRepository(_db);
            var gameRepo = new TicTacToeRepository(_db);

            var alice = new User("alice", "hash");
            var bob = new User("bob", "hash");
            userRepo.Add(alice);
            userRepo.Add(bob);

            var olderActive = new TicTacToeGame(alice.Id) { CreatedAtUtc = DateTime.UtcNow.AddMinutes(-10) };
            var newerActive = new TicTacToeGame(alice.Id) { CreatedAtUtc = DateTime.UtcNow.AddMinutes(-2) };
            var finished = new TicTacToeGame(alice.Id)
            {
                Status = TicTacToeStatus.Won,
                CreatedAtUtc = DateTime.UtcNow
            };

            gameRepo.Add(olderActive);
            gameRepo.Add(newerActive);
            gameRepo.Add(finished);
            await _unitOfWork.SaveChangesAsync();

            var active = await gameRepo.GetActiveByUserIdAsync(alice.Id);
            Assert.NotNull(active);
            Assert.Equal(newerActive.Id, active!.Id);

            Assert.NotNull(await gameRepo.GetByIdForUserAsync(newerActive.Id, alice.Id));
            Assert.Null(await gameRepo.GetByIdForUserAsync(newerActive.Id, bob.Id));
        }

        public void Dispose()
        {
            _db.Dispose();
            _connection.Dispose();
        }
    }
}
