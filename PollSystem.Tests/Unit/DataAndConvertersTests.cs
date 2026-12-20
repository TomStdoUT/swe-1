using PollSystem.Data;

namespace PollSystem.Tests.Unit
{
    public class DataAndConvertersTests
    {
        [Fact]
        public void UtcDateTimeConverter_ConvertToProvider_NormalizesLocalAndUnspecifiedToUtc()
        {
            var converter = new UtcDateTimeConverter();
            var local = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Local);
            var unspecified = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Unspecified);

            var toProvider = converter.ConvertToProviderExpression.Compile();
            var fromLocal = toProvider(local);
            var fromUnspecified = toProvider(unspecified);

            Assert.Equal(DateTimeKind.Utc, fromLocal.Kind);
            Assert.Equal(local.ToUniversalTime(), fromLocal);
            Assert.Equal(DateTimeKind.Utc, fromUnspecified.Kind);
            Assert.Equal(unspecified, new DateTime(fromUnspecified.Ticks, DateTimeKind.Unspecified));
        }

        [Fact]
        public void UtcDateTimeConverter_ConvertFromProvider_MarksDateTimeAsUtc()
        {
            var converter = new UtcDateTimeConverter();
            var raw = new DateTime(2026, 12, 19, 8, 30, 0, DateTimeKind.Unspecified);

            var converted = converter.ConvertFromProviderExpression.Compile()(raw);

            Assert.Equal(DateTimeKind.Utc, converted.Kind);
            Assert.Equal(raw.Ticks, converted.Ticks);
        }

        [Fact]
        public void AppDbContextFactory_CreateDbContext_ConfiguresSqliteContext()
        {
            var factory = new AppDbContextFactory();

            using var context = factory.CreateDbContext(Array.Empty<string>());

            Assert.NotNull(context);
            Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", context.Database.ProviderName);
        }
    }
}
