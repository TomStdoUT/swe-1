using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PollSystem.Models.DTOs;
using PollSystem.Services.Interfaces;

namespace PollSystem.Controllers
{
    [ApiController]
    [Route("api/tictactoe")]
    [Authorize]
    public sealed class TicTacToeController : ControllerBase
    {
        private readonly ITicTacToeService _gameService;

        public TicTacToeController(ITicTacToeService gameService)
        {
            _gameService = gameService;
        }

        [HttpGet("active")]
        public async Task<IActionResult> GetActiveGame(CancellationToken cancellationToken)
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized();

            try
            {
                var game = await _gameService.GetActiveGameAsync(userId, cancellationToken);
                return Ok(game);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Unauthorized(new { error = ex.Message });
            }
        }

        [HttpPost("start")]
        public async Task<IActionResult> StartGame(CancellationToken cancellationToken)
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized();

            try
            {
                var game = await _gameService.StartGameAsync(userId, cancellationToken);
                return Ok(game);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Unauthorized(new { error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [HttpPost("{gameId:guid}/move")]
        public async Task<IActionResult> MakeMove(
            Guid gameId,
            [FromBody] TicTacToeMoveRequestDto dto,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            if (!TryGetUserId(out var userId))
                return Unauthorized();

            try
            {
                var game = await _gameService.MakeMoveAsync(userId, gameId, dto.CellIndex, cancellationToken);
                return Ok(game);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Unauthorized(new { error = ex.Message });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { error = ex.Message });
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentOutOfRangeException)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        private bool TryGetUserId(out Guid userId) =>
            Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
