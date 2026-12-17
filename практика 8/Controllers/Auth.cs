using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using практика_8.Models;

namespace практика_8.Controllers
{
    [ApiController]
    [Route("api/v1/auth")]
    public class Auth : ControllerBase
    {
        private readonly JwtBdContext _db;
        private readonly IPasswordHasher<User> _hasher;
        private readonly IConfiguration _configuration;
        private readonly RefreshController _refreshService;
        private readonly RevokedController _revokedService;

        public Auth(JwtBdContext db, IPasswordHasher<User> hasher, IConfiguration configuration, RefreshController refreshService, RevokedController revokedService)
        {
            _db = db;
            _hasher = hasher;
            _configuration = configuration;
            _refreshService = refreshService;
            _revokedService = revokedService;
        }

        public record AuthRequest(string Login, string Password);

        [HttpPost("register")]
        public IActionResult Register(AuthRequest request)
        {
            if (_db.Users.Any(u => u.Login == request.Login))
                return Conflict("Логин уже существует");

            var user = new User
            {
                Login = request.Login,
                Role = "User"
            };

            user.PasswordHash = _hasher.HashPassword(user, request.Password);

            _db.Users.Add(user);
            _db.SaveChanges();
            return Ok("Вы зарегистрированы");
        }

        [HttpPost("login")]
        public IActionResult Login(AuthRequest request)
        {
            var user = _db.Users.FirstOrDefault(u => u.Login == request.Login);

            if (user == null)
                return Unauthorized("Неверный логин/пароль");

            var result = _hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);

            if (result == PasswordVerificationResult.Failed)
                return Unauthorized("Неверный логин/пароль");

            var token = GenerateJwtToken(user);
            return Ok(new { access_token = token });
        }

        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh(RefreshRequest request)
        {
            if (string.IsNullOrEmpty(request.RefreshToken)) 
                return Unauthorized();

            var storedToken = await _refreshService.GetValidTokenAsync(request.RefreshToken);

            if (storedToken == null) 
                return Unauthorized("просроченный или использованный токен");

            await _refreshService.RemoveTokenAsync(storedToken);
            var user = storedToken.User;
            var newJwt = GenerateJwtToken(user);
            var newRefreshToken = _refreshService.GenerateToken();
            await _refreshService.SaveTokenAsync(user.Id, newRefreshToken);

            return Ok(new
            { 
                access_token = newJwt, 
                refresh_token = newRefreshToken 
            });
        }

        [HttpPost("logout")]
        [Authorize]
        public async Task<IActionResult> Logout(RefreshRequest request)
        {
            if (string.IsNullOrEmpty(request.RefreshToken)) 
                return Unauthorized();

            var login = User.Identity!.Name;
            var jti = User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
            var expClaim = User.FindFirst(JwtRegisteredClaimNames.Exp)?.Value;

            if (string.IsNullOrEmpty(jti) || string.IsNullOrEmpty(expClaim)) 
                return Unauthorized();

            var storedToken = await _refreshService.GetValidTokenAsync(request.RefreshToken);

            if (storedToken == null) 
                return Unauthorized("Токен неизвестен или просрочен");

            if (storedToken.User.Login != login)
                return Forbid();

            var jwtExpiry = DateTimeOffset.FromUnixTimeSeconds(long.Parse(expClaim)).UtcDateTime;
            await _revokedService.RevokedTokenAsync(jti, jwtExpiry);
            await _refreshService.RemoveTokenAsync(storedToken);
            await _db.SaveChangesAsync();
            return NoContent();
        }

        private string GenerateJwtToken(User user)
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.Name, user.Login),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
            var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: "ExampleApi",
                audience: "ExampleApiClient",
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(30),
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}
