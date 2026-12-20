using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using PollSystem.Services;
using PollSystem.Services.Interfaces;

namespace PollSystem.Tests.Unit
{
    public class PollBackgroundWorkerTests
    {
        [Fact]
        public async Task ExecuteAsync_ValidCycle_RunsDailyChallengeAndResolvesClosedPolls()
        {
            var cycleCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var pollService = new Mock<IPollService>();
            pollService.Setup(s => s.EnsureDailyQuestionAsync()).Returns(Task.CompletedTask);
            pollService.Setup(s => s.ResolveClosedPollsAsync())
                .Returns(() =>
                {
                    cycleCompleted.TrySetResult();
                    return Task.CompletedTask;
                });

            var serviceProvider = new Mock<IServiceProvider>();
            serviceProvider.Setup(sp => sp.GetService(typeof(IPollService))).Returns(pollService.Object);

            var scope = new Mock<IServiceScope>();
            scope.SetupGet(s => s.ServiceProvider).Returns(serviceProvider.Object);

            var scopeFactory = new Mock<IServiceScopeFactory>();
            scopeFactory.Setup(f => f.CreateScope()).Returns(scope.Object);

            var logger = new Mock<ILogger<PollBackgroundWorker>>();

            using var worker = new PollBackgroundWorker(scopeFactory.Object, logger.Object);

            await worker.StartAsync(CancellationToken.None);
            await cycleCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await worker.StopAsync(CancellationToken.None);

            pollService.Verify(s => s.EnsureDailyQuestionAsync(), Times.Once);
            pollService.Verify(s => s.ResolveClosedPollsAsync(), Times.Once);
        }

        [Fact]
        public async Task ExecuteAsync_ServiceThrowsException_LogsErrorAndStopsCleanly()
        {
            var errorLogged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var pollService = new Mock<IPollService>();
            pollService.Setup(s => s.EnsureDailyQuestionAsync())
                .ThrowsAsync(new InvalidOperationException("Simulated worker failure"));

            var serviceProvider = new Mock<IServiceProvider>();
            serviceProvider.Setup(sp => sp.GetService(typeof(IPollService))).Returns(pollService.Object);

            var scope = new Mock<IServiceScope>();
            scope.SetupGet(s => s.ServiceProvider).Returns(serviceProvider.Object);

            var scopeFactory = new Mock<IServiceScopeFactory>();
            scopeFactory.Setup(f => f.CreateScope()).Returns(scope.Object);

            var logger = new Mock<ILogger<PollBackgroundWorker>>();
            logger.Setup(l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<InvalidOperationException>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()))
                .Callback(() => errorLogged.TrySetResult());

            using var worker = new PollBackgroundWorker(scopeFactory.Object, logger.Object);

            await worker.StartAsync(CancellationToken.None);
            await errorLogged.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await worker.StopAsync(CancellationToken.None);

            pollService.Verify(s => s.ResolveClosedPollsAsync(), Times.Never);
            logger.Verify(l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<InvalidOperationException>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
        }
    }
}
