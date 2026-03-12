using InventoryAPI.Data;
using InventoryAPI.DTOs;
using InventoryAPI.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace InventoryAPI.Services
{
    public class AuthService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        public AuthService(AppDbContext context,IConfiguration config)
        {
            _context = context;
            _config = config;
        }
        /// <summary>
        /// Register User
        /// </summary>
        /// <param name="dto"></param>
        /// <returns></returns>
        public async Task<string?> Register(RegisterDto dto)
        {
            // 1. Check if email already exists
            var email = dto.Email.Trim().ToLower();
            bool exists = await _context.Users.AnyAsync(user => user.Email == dto.Email);
            if (exists) return null; //Caller will handle this

            //2. Hash the password
            var passwordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password);

            //3.Create User Entity
            var user = new User
            {
                Username = dto.Username,
                Email = dto.Email,
                PasswordHash = passwordHash,
                CreatedAt = DateTime.UtcNow
            };

            //4. Save to DB
            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            return "registered";//Success
        }

        /// <summary>
        /// Login User
        /// </summary>
        /// <param name="dto"></param>
        /// <returns>Returns a User</returns>
        public async Task<string?> Login(LoginDto dto)
        {
            var user = await _context.Users.FirstOrDefaultAsync(x => x.Email == dto.Email);

            if (user == null) return null;

            bool validPassword = BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash);

            if (!validPassword) return null;

            return GenerateToken(user);
        }

        //TOKEN GENERATION
        private string GenerateToken(User user)
        {
            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(_config["Jwt:Key"]!) //! -> Null forgiving operator, i.e this value will not be null.
            );

            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            // Claims = data embedded inside the token
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Email,user.Email),
                new Claim(ClaimTypes.Name,user.Username)
            };

            var token = new JwtSecurityToken(
                issuer: _config["Jwt:Issuer"],
                audience: _config["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(
                    double.Parse(_config["Jwt:ExpiryMinutes"]!)
                ),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

    }
}
