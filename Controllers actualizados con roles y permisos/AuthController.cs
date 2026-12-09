
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ARKADesingAPI.DTOs;
using ARKADesingAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace ARKADesingAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly ArkaDbContext _context;
        private readonly IPasswordHasher<Usuario> _passwordHasher;
        private readonly IConfiguration _configuration;

        public AuthController(
            ArkaDbContext context,
            IPasswordHasher<Usuario> passwordHasher,
            IConfiguration configuration)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _configuration = configuration;
        }

        // POST: api/Auth/login
        [AllowAnonymous]
        [HttpPost("login")]
        public async Task<ActionResult<LoginResponseDto>> Login(LoginDto dto)
        {
            string correo = dto.Correo.Trim().ToLowerInvariant();

            var usuario = await _context.Usuarios
                .FirstOrDefaultAsync(u => u.Correo == correo);

            // No permitir cuentas inexistentes o desactivadas
            if (usuario == null || !usuario.Activo)
            {
                return Unauthorized(new
                {
                    mensaje = "Correo o contraseña incorrectos, o cuenta inactiva."
                });
            }

            // Verificar la contraseña con el hash almacenado
            var resultado = _passwordHasher.VerifyHashedPassword(
                usuario,
                usuario.ContrasenaHash,
                dto.Contrasena
            );

            if (resultado == PasswordVerificationResult.Failed)
            {
                return Unauthorized(new
                {
                    mensaje = "Correo o contraseña incorrectos, o cuenta inactiva."
                });
            }

            // Actualizar el hash si el algoritmo requiere renovarlo
            if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
            {
                usuario.ContrasenaHash = _passwordHasher.HashPassword(
                    usuario,
                    dto.Contrasena
                );

                await _context.SaveChangesAsync();
            }

            string? jwtKey = _configuration["Jwt:Key"];
            string? issuer = _configuration["Jwt:Issuer"];
            string? audience = _configuration["Jwt:Audience"];

            if (string.IsNullOrWhiteSpace(jwtKey) ||
                string.IsNullOrWhiteSpace(issuer) ||
                string.IsNullOrWhiteSpace(audience))
            {
                return StatusCode(500, new
                {
                    mensaje = "La configuración JWT está incompleta."
                });
            }

            // Datos que llevará el token
            var claims = new List<Claim>
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    usuario.IdUsuario.ToString()
                ),

                new Claim(ClaimTypes.Name, usuario.Nombre),

                new Claim(ClaimTypes.Email, usuario.Correo),

                new Claim(
                    ClaimTypes.Role,
                    usuario.Rol.Trim().ToLowerInvariant()
                ),

                new Claim(
                    JwtRegisteredClaimNames.Jti,
                    Guid.NewGuid().ToString()
                )
            };

            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey)
            );

            var credentials = new SigningCredentials(
                key,
                SecurityAlgorithms.HmacSha256
            );

            int minutos = _configuration.GetValue<int?>(
                "Jwt:ExpirationMinutes"
            ) ?? 60;

            var ahora = DateTime.UtcNow;
            var expiracion = ahora.AddMinutes(minutos);

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                notBefore: ahora,
                expires: expiracion,
                signingCredentials: credentials
            );

            string tokenGenerado =
                new JwtSecurityTokenHandler().WriteToken(token);

            return Ok(new LoginResponseDto
            {
                AccessToken = tokenGenerado,
                TokenType = "Bearer",
                ExpiresAtUtc = expiracion,
                Nombre = usuario.Nombre,
                Correo = usuario.Correo,
                Rol = usuario.Rol
            });
        }
    }
}