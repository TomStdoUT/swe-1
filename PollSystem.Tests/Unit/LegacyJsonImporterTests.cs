using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using PollSystem.Data;
using PollSystem.Models.Entities;

namespace PollSystem.Tests.Unit
{
    public class LegacyJsonImporterTests : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly AppDbContext _db;
        private readonly string _tempRoot;

        public LegacyJsonImporterTests()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(_connection)
                .Options;

            _db = new AppDbContext(options);
            _db.Database.Migrate();

            _tempRoot = Path.Combine(Path.GetTempPath(), $"poll_legacy_tests_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempRoot);
        }

        private LegacyJsonImporter CreateSut()
        {
            var env = new Mock<IWebHostEnvironment>();
            env.SetupGet(e => e.ContentRootPath).Returns(_tempRoot);
            return new LegacyJsonImporter(_db, env.Object);
        }

        [Fact]
        public async Task ImportIfDatabaseIsEmptyAsync_DatabaseAlreadyPopulated_SkipsImport()
        {
            _db.Users.Add(new User("existing", "hash", 100));
            await _db.SaveChangesAsync();

            var legacyUsers = new[]
            {
                new
                {
                    Id = Guid.NewGuid(),
                    Username = "legacy_user",
                    PasswordHash = "hash",
                    PointsBalance = 50
                }
            };
            await File.WriteAllTextAsync(
                Path.Combine(_tempRoot, "users.json"),
                JsonSerializer.Serialize(legacyUsers));

            var sut = CreateSut();
            await sut.ImportIfDatabaseIsEmptyAsync();

            Assert.Equal(1, await _db.Users.CountAsync());
            Assert.False(await _db.Users.AnyAsync(u => u.Username == "legacy_user"));
        }

        [Fact]
        public async Task ImportIfDatabaseIsEmptyAsync_NoLegacyFilesPresent_LeavesDatabaseEmpty()
        {
            var sut = CreateSut();
            await sut.ImportIfDatabaseIsEmptyAsync();

            Assert.Empty(await _db.Users.ToListAsync());
            Assert.Empty(await _db.Polls.ToListAsync());
        }

        [Fact]
        public async Task ImportIfDatabaseIsEmptyAsync_ValidFilesInRoot_ImportsAndSanitizesRecords()
        {
            var aliceId = Guid.NewGuid();
            var bobId = Guid.NewGuid();
            var unknownUserId = Guid.NewGuid();
            var pollId = Guid.NewGuid();

            var usersPayload = new[]
            {
                new
                {
                    Id = aliceId,
                    Username = "alice",
                    PasswordHash = "hash_a",
                    PointsBalance = 150,
                    FollowingUserIds = new[] { bobId, bobId, aliceId, unknownUserId },
                    PurchasedCosmetics = new[] { "gold_name", "GOLD_NAME", "vip_badge" }
                },
                new
                {
                    Id = bobId,
                    Username = "bob",
                    PasswordHash = "hash_b",
                    PointsBalance = 90,
                    FollowingUserIds = Array.Empty<Guid>(),
                    PurchasedCosmetics = Array.Empty<string>()
                }
            };

            var pollsPayload = new[]
            {
                new
                {
                    Id = pollId,
                    CreatorId = aliceId,
                    Question = "Imported poll?",
                    Category = "Technology",
                    Tags = new[] { "legacy", "dotnet" },
                    Options = new[] { new { text = "Yes" }, new { text = "No" } },
                    ClosingTime = DateTime.UtcNow.AddHours(2),
                    CreatedAt = DateTime.UtcNow.AddMinutes(-10),
                    AllowMultiple = false,
                    IsDailyChallenge = false,
                    NotificationsGenerated = false,
                    IsResolved = false,
                    Comments = new[]
                    {
                        new
                        {
                            Id = Guid.NewGuid(),
                            AuthorId = aliceId,
                            AuthorName = "alice",
                            Content = "Valid comment",
                            CreatedAt = DateTime.UtcNow
                        },
                        new
                        {
                            Id = Guid.NewGuid(),
                            AuthorId = unknownUserId,
                            AuthorName = "ghost",
                            Content = "Filtered comment",
                            CreatedAt = DateTime.UtcNow
                        }
                    },
                    Votes = new[]
                    {
                        new
                        {
                            Id = Guid.Empty,
                            UserId = bobId,
                            OptionIndices = new[] { 0 },
                            BettedPoints = 20,
                            IsEarlyBird = true
                        },
                        new
                        {
                            Id = Guid.NewGuid(),
                            UserId = unknownUserId,
                            OptionIndices = new[] { 1 },
                            BettedPoints = 10,
                            IsEarlyBird = false
                        }
                    }
                }
            };

            await File.WriteAllTextAsync(
                Path.Combine(_tempRoot, "users.json"),
                JsonSerializer.Serialize(usersPayload));
            await File.WriteAllTextAsync(
                Path.Combine(_tempRoot, "poll_snapshot.json"),
                JsonSerializer.Serialize(pollsPayload));

            var sut = CreateSut();
            await sut.ImportIfDatabaseIsEmptyAsync();

            var alice = await _db.Users
                .Include(u => u.Cosmetics)
                .Include(u => u.Following)
                .FirstAsync(u => u.Id == aliceId);

            Assert.Equal(2, alice.Cosmetics.Count);
            Assert.Single(alice.Following);
            Assert.Equal(bobId, alice.Following[0].FollowedId);

            var poll = await _db.Polls
                .Include(p => p.Options)
                .Include(p => p.Tags)
                .Include(p => p.Comments)
                .Include(p => p.Votes)
                    .ThenInclude(v => v.Selections)
                .FirstAsync(p => p.Id == pollId);

            Assert.Equal(2, poll.Options.Count);
            Assert.Equal(2, poll.Tags.Count);
            Assert.Single(poll.Comments);
            Assert.Equal("Valid comment", poll.Comments[0].Content);
            Assert.Single(poll.Votes);
            Assert.NotEqual(Guid.Empty, poll.Votes[0].Id);
            Assert.Equal(bobId, poll.Votes[0].UserId);
            Assert.True(poll.Votes[0].IsEarlyBird);
        }

        [Fact]
        public async Task ImportIfDatabaseIsEmptyAsync_BackendSubdirectoryAndLegacyVotesField_ImportsSuccessfully()
        {
            var backendDir = Path.Combine(_tempRoot, "backend");
            Directory.CreateDirectory(backendDir);

            var userId = Guid.NewGuid();
            var pollId = Guid.NewGuid();

            var usersPayload = new[]
            {
                new
                {
                    Id = userId,
                    Username = "sub_user",
                    PasswordHash = "hash",
                    PointsBalance = 120
                }
            };

            var pollsPayload = new[]
            {
                new
                {
                    Id = pollId,
                    CreatorId = userId,
                    Question = "Subdir poll?",
                    Category = "Fun",
                    Options = new[] { new { text = "A" }, new { text = "B" } },
                    ClosingTime = DateTime.UtcNow.AddHours(1),
                    CreatedAt = DateTime.UtcNow,
                    _votes = new[]
                    {
                        new
                        {
                            Id = Guid.NewGuid(),
                            UserId = userId,
                            OptionIndices = new[] { 1 },
                            BettedPoints = 15,
                            IsEarlyBird = false
                        }
                    }
                }
            };

            await File.WriteAllTextAsync(
                Path.Combine(backendDir, "users.json"),
                JsonSerializer.Serialize(usersPayload));
            await File.WriteAllTextAsync(
                Path.Combine(backendDir, "poll_snapshot.json"),
                JsonSerializer.Serialize(pollsPayload));

            var sut = CreateSut();
            await sut.ImportIfDatabaseIsEmptyAsync();

            var poll = await _db.Polls
                .Include(p => p.Votes)
                    .ThenInclude(v => v.Selections)
                .FirstAsync(p => p.Id == pollId);

            Assert.Single(poll.Votes);
            Assert.Equal(15, poll.Votes[0].BettedPoints);
            Assert.Equal(new List<int> { 1 }, poll.Votes[0].OptionIndices);
        }

        public void Dispose()
        {
            _db.Dispose();
            _connection.Dispose();
            if (Directory.Exists(_tempRoot))
                Directory.Delete(_tempRoot, recursive: true);
        }
    }
}