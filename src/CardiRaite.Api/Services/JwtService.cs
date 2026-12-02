using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CardiRaite.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace CardiRaite.Api.Services;

// Genera el token JWT que el usuario manda en cada petición
// protegida, en el encabezado: Authorization: Bearer <token>
public class JwtService
{
    private readonly IConfiguration _config;

    public JwtService(IConfiguration config)
    {
        _config = config;
    }

    public string GenerarToken(Usuario usuario)
    {
        // La clave está en appsettings.json (Jwt:Key).
        // En este proyecto es un valor DE EJEMPLO: en producción
        // debe venir de variables de entorno o de Azure Key Vault.
        var key = _config["Jwt:Key"] ?? throw new InvalidOperationException("Falta Jwt:Key en appsettings.");
        var issuer = _config["Jwt:Issuer"] ?? "CardiRaite";
        var audience = _config["Jwt:Audience"] ?? "CardiRaite";
        var minutos = int.TryParse(_config["Jwt:ExpiraEnMinutos"], out var m) ? m : 480;

        var claims = new[]
        {
            // "sub" = id del usuario. Los controladores lo leen con
            // User.FindFirstValue(ClaimTypes.NameIdentifier).
            new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new Claim(ClaimTypes.Name, usuario.NombreCompleto),
            new Claim(ClaimTypes.Email, usuario.CorreoInstitucional),
            // El rol viaja como claim, así [Authorize(Roles="Administrador")] funciona.
            new Claim(ClaimTypes.Role, usuario.Rol.ToString())
        };

        var credenciales = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(minutos),
            signingCredentials: credenciales);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
