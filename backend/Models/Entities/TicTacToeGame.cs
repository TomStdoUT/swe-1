using PollSystem.Models.Exceptions;

namespace PollSystem.Models.Entities
{
    public enum TicTacToeStatus
    {
        InProgress = 0,
        Won = 1,
        Lost = 2,
        Draw = 3
    }

    public class TicTacToeGame : IEntity
    {
        public const int FixedBet = 30;
        public const int WinPayout = 60;
        public const int DrawPayout = 30;

        private static readonly int[][] WinningLines =
        [
            [0, 1, 2],
            [3, 4, 5],
            [6, 7, 8],
            [0, 3, 6],
            [1, 4, 7],
            [2, 5, 8],
            [0, 4, 8],
            [2, 4, 6]
        ];

        private static readonly int[] Corners = [0, 2, 6, 8];

        public Guid Id { get; init; } = Guid.NewGuid();
        public Guid UserId { get; init; }
        public int BetAmount { get; init; } = FixedBet;
        public string Board { get; set; } = ".........";
        public TicTacToeStatus Status { get; set; } = TicTacToeStatus.InProgress;
        public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
        public DateTime? CompletedAtUtc { get; set; }

        public TicTacToeGame() { }

        public TicTacToeGame(Guid userId)
        {
            if (userId == Guid.Empty)
                throw new ArgumentException("User ID cannot be empty.", nameof(userId));

            UserId = userId;
            BetAmount = FixedBet;

            var cells = Enumerable.Repeat('.', 9).ToArray();
            var openingCorner = Corners[Random.Shared.Next(Corners.Length)];
            cells[openingCorner] = 'O';

            Board = new string(cells);
            Status = TicTacToeStatus.InProgress;
            CreatedAtUtc = DateTime.UtcNow;
        }

        public void ApplyHumanMoveAndBotReply(int cellIndex)
        {
            if (Status != TicTacToeStatus.InProgress)
                throw new InvalidOperationException("This game has already finished.");

            if (cellIndex < 0 || cellIndex > 8)
                throw new ArgumentOutOfRangeException(nameof(cellIndex), "Cell index must be between 0 and 8.");

            var cells = Board.ToCharArray();
            if (cells[cellIndex] != '.')
                throw new InvalidOperationException("Selected cell is already occupied.");

            cells[cellIndex] = 'X';

            var afterHumanWinner = CheckWinner(cells);
            if (afterHumanWinner == 'X')
            {
                Board = new string(cells);
                Status = TicTacToeStatus.Won;
                CompletedAtUtc = DateTime.UtcNow;
                return;
            }

            if (IsBoardFull(cells))
            {
                Board = new string(cells);
                Status = TicTacToeStatus.Draw;
                CompletedAtUtc = DateTime.UtcNow;
                return;
            }

            var botMove = ChooseBotMove(cells);
            if (botMove >= 0)
            {
                cells[botMove] = 'O';
            }

            Board = new string(cells);

            var afterBotWinner = CheckWinner(cells);
            if (afterBotWinner == 'O')
            {
                Status = TicTacToeStatus.Lost;
                CompletedAtUtc = DateTime.UtcNow;
            }
            else if (afterBotWinner == 'X')
            {
                Status = TicTacToeStatus.Won;
                CompletedAtUtc = DateTime.UtcNow;
            }
            else if (IsBoardFull(cells))
            {
                Status = TicTacToeStatus.Draw;
                CompletedAtUtc = DateTime.UtcNow;
            }
        }

        public int GetPayoutPoints() => Status switch
        {
            TicTacToeStatus.Won => WinPayout,
            TicTacToeStatus.Draw => DrawPayout,
            _ => 0
        };

        private static int ChooseBotMove(char[] cells)
        {
            var available = GetEmptyCells(cells);
            if (available.Count == 0)
                return -1;

            foreach (var idx in available)
            {
                cells[idx] = 'O';
                var wins = CheckWinner(cells) == 'O';
                cells[idx] = '.';
                if (wins) return idx;
            }

            foreach (var idx in available)
            {
                cells[idx] = 'X';
                var humanWins = CheckWinner(cells) == 'X';
                cells[idx] = '.';
                if (humanWins) return idx;
            }

            var oCount = cells.Count(c => c == 'O');
            var xCount = cells.Count(c => c == 'X');
            if (oCount <= 1 && xCount <= 1)
            {
                var openCorners = Corners.Where(c => cells[c] == '.').ToList();
                if (openCorners.Count > 0)
                    return openCorners[Random.Shared.Next(openCorners.Count)];
            }

            var bestScore = int.MinValue;
            var bestMoves = new List<int>();

            foreach (var idx in available)
            {
                cells[idx] = 'O';
                var score = Minimax(cells, isMaximizing: false, depth: 0);
                cells[idx] = '.';

                if (score > bestScore)
                {
                    bestScore = score;
                    bestMoves.Clear();
                    bestMoves.Add(idx);
                }
                else if (score == bestScore)
                {
                    bestMoves.Add(idx);
                }
            }

            return bestMoves[Random.Shared.Next(bestMoves.Count)];
        }

        private static int Minimax(char[] cells, bool isMaximizing, int depth)
        {
            var winner = CheckWinner(cells);
            if (winner == 'O') return 10 - depth;
            if (winner == 'X') return depth - 10;
            if (IsBoardFull(cells)) return 0;

            var available = GetEmptyCells(cells);
            if (isMaximizing)
            {
                var best = int.MinValue;
                foreach (var idx in available)
                {
                    cells[idx] = 'O';
                    var score = Minimax(cells, false, depth + 1);
                    cells[idx] = '.';
                    if (score > best) best = score;
                }
                return best;
            }
            else
            {
                var best = int.MaxValue;
                foreach (var idx in available)
                {
                    cells[idx] = 'X';
                    var score = Minimax(cells, true, depth + 1);
                    cells[idx] = '.';
                    if (score < best) best = score;
                }
                return best;
            }
        }

        private static char? CheckWinner(char[] cells)
        {
            foreach (var line in WinningLines)
            {
                var a = cells[line[0]];
                if (a != '.' && a == cells[line[1]] && a == cells[line[2]])
                    return a;
            }
            return null;
        }

        private static bool IsBoardFull(char[] cells) => cells.All(c => c != '.');

        private static List<int> GetEmptyCells(char[] cells)
        {
            var empty = new List<int>();
            for (var i = 0; i < cells.Length; i++)
            {
                if (cells[i] == '.') empty.Add(i);
            }
            return empty;
        }
    }
}
