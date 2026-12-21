using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Bullet_Not_Heaven_DB.Data;
using Bullet_Not_Heaven_DB.Models;
using Bullet_Not_Heaven_DB.Services;

namespace Bullet_Not_Heaven_DB.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private const int MinUsernameLength = 3;
        private const int MaxUsernameLength = 50;
        private const int MinPasswordLength = 4;
        private const int MaxPasswordLength = 100;

        private readonly AppDbContext _context;
        private readonly ISessionTokenService _sessionTokens;

        public AuthController(AppDbContext context, ISessionTokenService sessionTokens)
        {
            _context = context;
            _sessionTokens = sessionTokens;
        }

        public class AuthRequest
        {
            public string? Username { get; set; }
            public string? Password { get; set; }
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] AuthRequest? request)
        {
            if (request == null)
            {
                return BadRequest("Brak danych rejestracji.");
            }

            var username = request.Username?.Trim() ?? string.Empty;
            var password = request.Password ?? string.Empty;

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                return BadRequest("Nazwa użytkownika i hasło są wymagane.");
            }

            if (username.Length < MinUsernameLength || username.Length > MaxUsernameLength)
            {
                return BadRequest($"Nazwa użytkownika musi mieć od {MinUsernameLength} do {MaxUsernameLength} znaków.");
            }

            if (password.Length < MinPasswordLength || password.Length > MaxPasswordLength)
            {
                return BadRequest($"Hasło musi mieć od {MinPasswordLength} do {MaxPasswordLength} znaków.");
            }

            if (await _context.Users.AnyAsync(u => u.Username == username))
            {
                return BadRequest("Użytkownik o takiej nazwie już istnieje.");
            }

            var user = new User
            {
                Username = username,
                // Bezpieczne haszowanie hasła przed zapisem do bazy
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password)
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Konto zostało pomyślnie utworzone." });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] AuthRequest? request)
        {
            if (request == null)
            {
                return BadRequest("Brak danych logowania.");
            }

            var username = request.Username?.Trim() ?? string.Empty;
            var password = request.Password ?? string.Empty;

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                return BadRequest("Nazwa użytkownika i hasło są wymagane.");
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);

            // Weryfikacja loginu oraz zgodności skrótu hasła
            if (user == null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            {
                return Unauthorized("Nieprawidłowa nazwa użytkownika lub hasło.");
            }

            var token = _sessionTokens.CreateToken(user.Id);

            return Ok(new { message = "Zalogowano pomyślnie.", userId = user.Id, token = token });
        }
    }
}