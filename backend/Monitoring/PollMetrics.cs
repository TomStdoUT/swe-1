using System.Diagnostics.Metrics;

namespace PollSystem.Monitoring
{
    public static class PollMetrics
    {
        public static readonly Meter Meter = new("PollSystem");

        public static readonly Counter<long> PollsCreated =
            Meter.CreateCounter<long>("pulsepoll.polls.created");

        public static readonly Counter<long> VotesCast =
            Meter.CreateCounter<long>("pulsepoll.votes.cast");

        public static readonly Counter<long> PollsBoosted =
            Meter.CreateCounter<long>("pulsepoll.polls.boosted");

        public static readonly Counter<long> RouletteSpins =
            Meter.CreateCounter<long>("pulsepoll.roulette.spins");

        public static readonly Counter<long> TicTacToeGamesStarted =
            Meter.CreateCounter<long>("pulsepoll.tictactoe.started");

        public static readonly Counter<long> TicTacToeGamesCompleted =
            Meter.CreateCounter<long>("pulsepoll.tictactoe.completed");
    }
}
