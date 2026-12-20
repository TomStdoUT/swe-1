using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace PollSystem.Tests.Integration
{
    public class TicTacToeIntegrationTests : IClassFixture<CustomWebApplicationFactory>
    {
        private readonly CustomWebApplicationFactory _factory;

        public TicTacToeIntegrationTests(CustomWebApplicationFactory factory)
        {
            _factory = factory;
        }

        private async Task<HttpClient> RegisterAuthenticatedClientAsync(string prefix)
        {
            var client = _factory.CreateClient();
            var username = $"{prefix}_{Guid.NewGuid():N}"[..16];
            var password = "StrongPassword123";

            var response = await client.PostAsJsonAsync("/api/register", new { username, password });
            response.EnsureSuccessStatusCode();

            var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
            var token = payload.GetProperty("token").GetString();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        [Fact]
        public async Task TicTacToeEndpoints_WithoutToken_ReturnUnauthorized()
        {
            var client = _factory.CreateClient();

            var activeRes = await client.GetAsync("/api/tictactoe/active");
            var startRes = await client.PostAsync("/api/tictactoe/start", null);
            var moveRes = await client.PostAsJsonAsync($"/api/tictactoe/{Guid.NewGuid()}/move", new { cellIndex = 4 });

            Assert.Equal(HttpStatusCode.Unauthorized, activeRes.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, startRes.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, moveRes.StatusCode);
        }

        [Fact]
        public async Task StartAndMove_ValidFlow_Deducts30PointsAndAdvancesBoard()
        {
            var client = await RegisterAuthenticatedClientAsync("ttt");

            var startResponse = await client.PostAsync("/api/tictactoe/start", null);
            Assert.Equal(HttpStatusCode.OK, startResponse.StatusCode);

            var started = await startResponse.Content.ReadFromJsonAsync<JsonElement>();
            var gameId = started.GetProperty("gameId").GetGuid();
            var board = started.GetProperty("board").GetString()!;

            Assert.Equal(9, board.Length);
            Assert.Equal(70, started.GetProperty("remainingPointsBalance").GetInt32());

            var openCell = board.IndexOf('.');
            var moveResponse = await client.PostAsJsonAsync($"/api/tictactoe/{gameId}/move", new { cellIndex = openCell });
            Assert.Equal(HttpStatusCode.OK, moveResponse.StatusCode);

            var afterMove = await moveResponse.Content.ReadFromJsonAsync<JsonElement>();
            var updatedBoard = afterMove.GetProperty("board").GetString()!;
            Assert.NotEqual(board, updatedBoard);
            Assert.True(updatedBoard.Count(c => c == 'X') >= 1);
            Assert.True(updatedBoard.Count(c => c == 'O') >= 1);
        }

        [Fact]
        public async Task Move_OccupiedCell_ReturnsBadRequest()
        {
            var client = await RegisterAuthenticatedClientAsync("ttto");

            var startResponse = await client.PostAsync("/api/tictactoe/start", null);
            startResponse.EnsureSuccessStatusCode();
            var started = await startResponse.Content.ReadFromJsonAsync<JsonElement>();
            var gameId = started.GetProperty("gameId").GetGuid();
            var board = started.GetProperty("board").GetString()!;
            var botCell = board.IndexOf('O');

            var invalidMoveResponse = await client.PostAsJsonAsync(
                $"/api/tictactoe/{gameId}/move",
                new { cellIndex = botCell });

            Assert.Equal(HttpStatusCode.BadRequest, invalidMoveResponse.StatusCode);
        }
    }
}
