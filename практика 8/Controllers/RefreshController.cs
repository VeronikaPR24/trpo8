using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using практика_8.Models;

namespace практика_8.Controllers
{
    public class RefreshController
    {
        private readonly JwtBdContext _db;

        public RefreshController(JwtBdContext db)
        {
            _db = db;
        }

        public string GenerateToken()
        {
            var randomBytes = RandomNumberGenerator.GetBytes(32);
            return Convert.ToBase64String(randomBytes);
        }

        public string HashToken(string token)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
            return Convert.ToHexString(bytes).ToLower();
        }

        public async System.Threading.Tasks.Task SaveTokenAsync(int userId, string token)
        {
            var refreshToken = new RefreshToken
            {
                UserId = userId,
                TokenHash = HashToken(token),
                ExpireAt = DateTime.UtcNow.AddDays(7)
            };
            _db.RefreshTokens.Add(refreshToken);
            await _db.SaveChangesAsync();
        }

        public async Task<RefreshToken?> GetValidTokenAsync(string token)
        {
            var hash = HashToken(token);
            var refreshToken = await _db.RefreshTokens
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.TokenHash == hash && r.ExpireAt > DateTime.UtcNow);

            return refreshToken;
        }
        public async System.Threading.Tasks.Task RemoveTokenAsync(RefreshToken token)
        {
            _db.RefreshTokens.Remove(token);
            await _db.SaveChangesAsync();
        }
    }
}