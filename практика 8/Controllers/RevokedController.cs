using Microsoft.EntityFrameworkCore;
using практика_8.Models;

namespace практика_8.Controllers
{
    public class RevokedController
    {
        private readonly JwtBdContext _db;

        public RevokedController(JwtBdContext db)
        {
            _db = db;
        }

        public async Task<bool> IsTokenRevokedAsync(string jti)
        {
            var expired = await _db.RevokedTokens.Where(t => t.ExpireAt < DateTime.UtcNow).ToListAsync();

            if (expired.Any())
            {
                _db.RevokedTokens.RemoveRange(expired);
                await _db.SaveChangesAsync();
            }

            return await _db.RevokedTokens.AnyAsync(t => t.Jti == jti);
        }

        public async System.Threading.Tasks.Task RevokedTokenAsync(string jti, DateTime expiresAt)
        {
            var revoked = new RevokedToken
            {
                Jti = jti,
                ExpireAt = expiresAt
            };
            _db.RevokedTokens.Add(revoked);
        }
    }
}
