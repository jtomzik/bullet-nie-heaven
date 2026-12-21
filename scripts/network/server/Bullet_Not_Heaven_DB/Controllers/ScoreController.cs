using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Bullet_Not_Heaven_DB.Data;
using Bullet_Not_Heaven_DB.Models;
using Bullet_Not_Heaven_DB.Services;

namespace Bullet_Not_Heaven_DB.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ScoreController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ISessionTokenService _sessionTokens;

        public ScoreController(AppDbContext context, ISessionTokenService sessionTokens)
        {
            _context = context;
            _sessionTokens = sessionTokens;
        }

        // DTO określające, co gra wyśle po zakończeniu rundy
        public class ScoreRequest
        {
            public int UserId { get; set; }
            public int SurvivalTimeInSeconds { get; set; }
            public int EnemiesKilled { get; set; }
        }

        // POST: /api/score
        // Endpoint wywoływany przez grę po ekranie Game Over
        [HttpPost]
        public async Task<IActionResult> SubmitScore([FromBody] ScoreRequest? request)
        {
            if (!TryExtractBearerToken(out var token) || !_sessionTokens.TryValidateToken(token, out var authenticatedUserId))
            {
                return Unauthorized("Wymagany jest ważny token sesji (Authorization: Bearer <token>).");
            }

            if (request == null)
            {
                return BadRequest("Brak danych wyniku.");
            }

            if (request.UserId != 0 && request.UserId != authenticatedUserId)
            {
                return StatusCode(StatusCodes.Status403Forbidden, "Brak uprawnień do zapisu wyniku dla innego użytkownika.");
            }

            if (request.SurvivalTimeInSeconds < 0 || request.EnemiesKilled < 0)
            {
                return BadRequest("Czas przetrwania oraz liczba pokonanych wrogów nie mogą być ujemne.");
            }

            var userExists = await _context.Users.AnyAsync(u => u.Id == authenticatedUserId);
            if (!userExists)
            {
                return Unauthorized("Konto powiązane z sesją nie istnieje.");
            }

            var score = new Score
            {
                UserId = authenticatedUserId,
                SurvivalTimeInSeconds = request.SurvivalTimeInSeconds,
                EnemiesKilled = request.EnemiesKilled
            };

            _context.Scores.Add(score);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Wynik zapisany na serwerze." });
        }

        private bool TryExtractBearerToken(out string token)
        {
            token = string.Empty;
            var headerValue = Request.Headers.Authorization.ToString();
            if (string.IsNullOrWhiteSpace(headerValue))
            {
                return false;
            }

            if (!AuthenticationHeaderValue.TryParse(headerValue, out var authHeader)
                || !string.Equals(authHeader.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(authHeader.Parameter))
            {
                return false;
            }

            token = authHeader.Parameter.Trim();
            return true;
        }

        // GET: /api/score/top10
        // Endpoint wywoływany przez grę w Menu Głównym
        [HttpGet("top10")]
        public async Task<IActionResult> GetTop10()
        {
            var topScores = await _context.Scores
                .Include(s => s.User) // Pobieramy też dane z tabeli User, żeby mieć nazwę gracza
                .OrderByDescending(s => s.SurvivalTimeInSeconds) // Sortujemy malejąco po czasie przetrwania
                .ThenByDescending(s => s.EnemiesKilled) // W przypadku remisu czasowego decydują zabicia
                .Take(10) // Zgodnie z wymogami pobieramy tylko TOP 10 najlepszych wyników
                .Select(s => new
                {
                    Username = s.User!.Username,
                    SurvivalTimeInSeconds = s.SurvivalTimeInSeconds,
                    EnemiesKilled = s.EnemiesKilled
                })
                .ToListAsync();

            return Ok(topScores);
        }
    }
}