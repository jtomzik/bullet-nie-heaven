using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Bullet_Not_Heaven_DB.Services
{
    public interface ISessionTokenService
    {
        string CreateToken(int userId);
        bool TryValidateToken(string? token, out int userId);
        void RevokeToken(string? token);
    }

    public class SessionTokenService : ISessionTokenService
    {
        private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(24);
        private readonly ConcurrentDictionary<string, SessionEntry> _sessions = new(StringComparer.Ordinal);

        private sealed record SessionEntry(int UserId, DateTime ExpiresAtUtc);

        public string CreateToken(int userId)
        {
            PruneExpiredTokens();

            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            _sessions[token] = new SessionEntry(userId, DateTime.UtcNow.Add(TokenLifetime));
            return token;
        }

        public bool TryValidateToken(string? token, out int userId)
        {
            userId = 0;
            if (string.IsNullOrWhiteSpace(token))
            {
                return false;
            }

            if (!_sessions.TryGetValue(token, out var entry))
            {
                return false;
            }

            if (entry.ExpiresAtUtc <= DateTime.UtcNow)
            {
                _sessions.TryRemove(token, out _);
                return false;
            }

            userId = entry.UserId;
            return true;
        }

        public void RevokeToken(string? token)
        {
            if (!string.IsNullOrWhiteSpace(token))
            {
                _sessions.TryRemove(token, out _);
            }
        }

        private void PruneExpiredTokens()
        {
            var now = DateTime.UtcNow;
            foreach (var kvp in _sessions)
            {
                if (kvp.Value.ExpiresAtUtc <= now)
                {
                    _sessions.TryRemove(kvp.Key, out _);
                }
            }
        }
    }
}
