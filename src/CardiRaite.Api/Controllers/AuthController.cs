using System.Security.Cryptography;
using System.Text;
using CardiRaite.Api.Data;
using CardiRaite.Api.Dtos;
using CardiRaite.Api.Models;
using CardiRaite.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CardiRaite.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting("auth")]
public class AuthController : ControllerBase
{
    private const string NombreCookieSesion = "cr_session";
    // Límites de la verificación de correo (Fase 1).
    private const int CodigoDuracionMinutos = 15;   // El código vence a los 15 minutos.
    private const int MaxIntentos = 5;              // A los 5 fallos el código se invalida.
    private const int CooldownReenvioSegundos = 60; // Esperar 60 s entre un código y otro.
    private const int MaxCodigosPorHora = 5;        // Máximo 5 códigos en la última hora.

    private readonly CardiRaiteDbContext _db;
    private readonly JwtService _jwt;
    private readonly IConfiguration _config;
    private readonly IEmailService _email;
    private readonly IWebHostEnvironment _env;
    private readonly PasswordHasher<Usuario> _hasher = new();

    public AuthController(CardiRaiteDbContext db, JwtService jwt, IConfiguration config, IEmailService email, IWebHostEnvironment env)
    {
        _db = db; _jwt = jwt; _config = config; _email = email; _env = env;
    }

    // POST api/auth/registro — Crea un pasajero.
    // CAMBIO Fase 1: ya NO devuelve token. El alumno nace con
    // CorreoVerificado=false y debe escribir el código de 6 dígitos
    // que le llega a su correo institucional (verificar-correo).
    [HttpPost("registro")]
    public async Task<IActionResult> Registro(RegistroDto dto)
    {
        var correo = dto.CorreoInstitucional.Trim().ToLowerInvariant();
        var matricula = dto.Matricula.Trim().ToUpperInvariant();

        // 1) Correo institucional: el dominio se configura en
        // appsettings.json (AllowedEmailDomains). Por defecto uttt.edu.mx,
        // hay que confirmar el dominio exacto con la universidad.
        var dominios = _config.GetSection("AllowedEmailDomains").Get<string[]>()
                       ?? new[] { "uttt.edu.mx" };
        var dominio = correo.Split('@').LastOrDefault()?.ToLowerInvariant();
        if (dominio == null || !dominios.Any(d => d.Equals(dominio, StringComparison.OrdinalIgnoreCase)))
            return BadRequest($"El correo debe ser institucional ({string.Join(", ", dominios)}).");

        // No revelar cuál correo o matrícula ya existe: eso permite
        // enumerar cuentas institucionales desde internet.
        if (await _db.Usuarios.AnyAsync(u => u.CorreoInstitucional == correo) ||
            await _db.Usuarios.AnyAsync(u => u.Matricula == matricula))
            return BadRequest("No se pudo completar el registro con esos datos.");

        var usuario = new Usuario
        {
            NombreCompleto = dto.NombreCompleto.Trim(),
            Matricula = matricula,
            CorreoInstitucional = correo,
            Telefono = dto.Telefono.Trim(),
            // Las fotos solo se aceptan mediante /api/usuarios/yo/foto,
            // después de validar el archivo. Nunca confiar en una URL del
            // cliente durante el registro.
            FotoPerfilUrl = null,
            ContactoEmergencia = string.IsNullOrWhiteSpace(dto.ContactoEmergencia) ? null : dto.ContactoEmergencia.Trim(),
            Carrera = string.IsNullOrWhiteSpace(dto.Carrera) ? null : dto.Carrera.Trim(),
            Rol = RolUsuario.Pasajero,
            CorreoVerificado = false
        };
        usuario.PasswordHash = _hasher.HashPassword(usuario, dto.Password);

        _db.Usuarios.Add(usuario);
        await _db.SaveChangesAsync();

        // Genera y envía el primer código de verificación.
        var enviado = await GenerarYEnviarCodigoAsync(usuario);
        if (!enviado)
            return StatusCode(503, new
            {
                codigo = "CORREO_NO_CONFIGURADO",
                mensaje = "Tu cuenta se creó, pero no pudimos enviarte el código de verificación. Pide uno nuevo en unos minutos.",
                correlationId = CorrelationId()
            });

        return StatusCode(201, new RegistroRespuestaDto(
            "Te enviamos un código de 6 dígitos a tu correo institucional. Revísalo para activar tu cuenta.",
            usuario.CorreoInstitucional,
            true));
    }

    // POST api/auth/verificar-correo — Activa la cuenta con el código.
    // Si el código es correcto, marca el correo como verificado y
    // devuelve el token (auto-login, igual que el login normal).
    [HttpPost("verificar-correo")]
    public async Task<IActionResult> VerificarCorreo(VerificarCorreoDto dto)
    {
        var correo = dto.CorreoInstitucional.Trim().ToLowerInvariant();
        var usuario = await _db.Usuarios
            .FirstOrDefaultAsync(u => u.CorreoInstitucional == correo);
        // Si el correo no existe, se responde lo mismo que si el
        // código fuera inválido: no se le dice a nadie qué correos
        // están registrados.
        if (usuario == null)
            return BadRequest(new
            {
                codigo = "CODIGO_INVALIDO_O_EXPIRADO",
                mensaje = "El código no es válido o ya venció. Pide un código nuevo.",
                correlationId = CorrelationId()
            });

        if (usuario.CorreoVerificado)
            return BadRequest(new
            {
                codigo = "CORREO_YA_VERIFICADO",
                mensaje = "Tu correo ya está verificado. Inicia sesión con tu contraseña.",
                correlationId = CorrelationId()
            });

        // El código vigente más reciente: sin usar y sin expirar.
        var ahora = DateTime.UtcNow;
        var verificacion = await _db.VerificacionesCorreo
            .Where(v => v.UsuarioId == usuario.Id && !v.Usado && v.FechaExpiracion > ahora)
            .OrderByDescending(v => v.FechaCreacion)
            .FirstOrDefaultAsync();

        if (verificacion == null)
            return BadRequest(new
            {
                codigo = "CODIGO_INVALIDO_O_EXPIRADO",
                mensaje = "El código no es válido o ya venció. Pide un código nuevo.",
                correlationId = CorrelationId()
            });

        // Se compara el hash, nunca el código en texto. Comparación
        // en tiempo constante para no filtrar información por el
        // tiempo que tarda la respuesta.
        var hashRecibido = HashCodigo(dto.Codigo.Trim());
        var coincide = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(verificacion.CodigoHash),
            Encoding.UTF8.GetBytes(hashRecibido));

        if (!coincide)
        {
            verificacion.Intentos++;
            if (verificacion.Intentos >= MaxIntentos)
            {
                // 5 fallos: el código queda invalidado, hay que
                // pedir uno nuevo. Así no se puede adivinar el
                // código a fuerza bruta (solo 5 intentos por código).
                verificacion.Usado = true;
                await _db.SaveChangesAsync();
                return BadRequest(new
                {
                    codigo = "CODIGO_INVALIDO_O_EXPIRADO",
                    mensaje = "Superaste los 5 intentos con este código. Pide un código nuevo.",
                    correlationId = CorrelationId()
                });
            }
            await _db.SaveChangesAsync();
            var restantes = MaxIntentos - verificacion.Intentos;
            return BadRequest(new
            {
                codigo = "CODIGO_INCORRECTO",
                mensaje = $"El código no es correcto. Te quedan {restantes} intento(s).",
                correlationId = CorrelationId()
            });
        }

        verificacion.Usado = true;
        verificacion.FechaUso = ahora;
        usuario.CorreoVerificado = true;
        usuario.FechaVerificacionCorreo = ahora;
        await _db.SaveChangesAsync();

        EmitirCookieSesion(usuario);
        return Ok(new AuthRespuestaDto(
            null, usuario.Id, usuario.NombreCompleto,
            usuario.CorreoInstitucional, usuario.Rol, usuario.EstadoConductor));
    }

    // POST api/auth/reenviar-codigo — Pide un código nuevo.
    // Cooldown de 60 s desde el último código y máximo 5 códigos
    // en la última hora, para que nadie abuse del envío de correos.
    [HttpPost("reenviar-codigo")]
    public async Task<IActionResult> ReenviarCodigo(ReenviarCodigoDto dto)
    {
        var correo = dto.CorreoInstitucional.Trim().ToLowerInvariant();
        var usuario = await _db.Usuarios
            .FirstOrDefaultAsync(u => u.CorreoInstitucional == correo);
        if (usuario == null)
            return Ok(new
            {
                mensaje = "Si existe una cuenta pendiente de verificación, recibirá un código nuevo.",
                correoInstitucional = correo
            });

        if (usuario.CorreoVerificado)
            return BadRequest(new
            {
                codigo = "CORREO_YA_VERIFICADO",
                mensaje = "Tu correo ya está verificado. Inicia sesión con tu contraseña.",
                correlationId = CorrelationId()
            });

        var ahora = DateTime.UtcNow;

        // Cooldown: 60 s desde el último código generado.
        var ultimo = await _db.VerificacionesCorreo
            .Where(v => v.UsuarioId == usuario.Id)
            .OrderByDescending(v => v.FechaCreacion)
            .FirstOrDefaultAsync();
        if (ultimo != null)
        {
            var segundosPasados = (ahora - ultimo.FechaCreacion).TotalSeconds;
            if (segundosPasados < CooldownReenvioSegundos)
            {
                var restantes = CooldownReenvioSegundos - (int)segundosPasados;
                return StatusCode(429, new
                {
                    codigo = "REENVIO_MUY_PRONTO",
                    mensaje = $"Espera {restantes} segundo(s) para pedir otro código.",
                    segundosRestantes = restantes,
                    correlationId = CorrelationId()
                });
            }
        }

        // Máximo 5 códigos en la última hora.
        var codigosUltimaHora = await _db.VerificacionesCorreo
            .CountAsync(v => v.UsuarioId == usuario.Id
                && v.FechaCreacion > ahora.AddHours(-1));
        if (codigosUltimaHora >= MaxCodigosPorHora)
            return StatusCode(429, new
            {
                codigo = "DEMASIADOS_CODIGOS",
                mensaje = "Ya pediste varios códigos en la última hora. Espera un poco e inténtalo de nuevo.",
                correlationId = CorrelationId()
            });

        var enviado = await GenerarYEnviarCodigoAsync(usuario);
        if (!enviado)
            return StatusCode(503, new
            {
                codigo = "CORREO_NO_CONFIGURADO",
                mensaje = "No pudimos enviarte el código. Inténtalo más tarde o avisa al administrador.",
                correlationId = CorrelationId()
            });

        return Ok(new
        {
            mensaje = "Te enviamos un código nuevo de 6 dígitos a tu correo institucional.",
            correoInstitucional = usuario.CorreoInstitucional
        });
    }

    // POST api/auth/login
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        // Errores de login con el formato uniforme de la Fase 0:
        // { codigo, mensaje, correlationId }. El correlationId lo pone
        // el middleware de errores en HttpContext.Items. La
        // uniformización de TODOS los controladores es trabajo de la
        // Fase 3 (patrón Result<T>); aquí se hace en login porque es
        // el endpoint más sensible a ataques de fuerza bruta.
        var correo = dto.CorreoInstitucional.Trim().ToLowerInvariant();
        var usuario = await _db.Usuarios
            .FirstOrDefaultAsync(u => u.CorreoInstitucional == correo);
        if (usuario == null) return Unauthorized(new
        {
            codigo = "CREDENCIALES_INVALIDAS",
            mensaje = "Correo o contraseña incorrectos.",
            correlationId = CorrelationId()
        });
        if (usuario.Suspendido) return Unauthorized(new
        {
            codigo = "CREDENCIALES_INVALIDAS",
            mensaje = "Correo o contraseña incorrectos.",
            correlationId = CorrelationId()
        });

        var resultado = _hasher.VerifyHashedPassword(usuario, usuario.PasswordHash, dto.Password);
        if (resultado == PasswordVerificationResult.Failed)
            return Unauthorized(new
            {
                codigo = "CREDENCIALES_INVALIDAS",
                mensaje = "Correo o contraseña incorrectos.",
                correlationId = CorrelationId()
            });

        // Fase 1: sin correo verificado no hay token. El orden
        // importa: primero se comprueba la contraseña (para no
        // revelar si el correo existe o está verificado) y solo
        // después se exige la verificación.
        if (!usuario.CorreoVerificado)
            return StatusCode(403, new
            {
                codigo = "CORREO_NO_VERIFICADO",
                mensaje = "Tu correo aún no está verificado. Revisa tu correo institucional o pide un código nuevo.",
                correlationId = CorrelationId()
            });

        EmitirCookieSesion(usuario);
        return Ok(new AuthRespuestaDto(
            null, usuario.Id, usuario.NombreCompleto,
            usuario.CorreoInstitucional, usuario.Rol, usuario.EstadoConductor));
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(NombreCookieSesion, new CookieOptions
        {
            HttpOnly = true,
            Secure = !_env.IsDevelopment() || Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/"
        });
        return NoContent();
    }

    // --- Ayudantes privados ---

    private string CorrelationId() =>
        HttpContext.Items["CorrelationId"]?.ToString() ?? string.Empty;

    private void EmitirCookieSesion(Usuario usuario)
    {
        var minutos = int.TryParse(_config["Jwt:ExpiraEnMinutos"], out var m) ? m : 60;
        Response.Cookies.Append(NombreCookieSesion, _jwt.GenerarToken(usuario), new CookieOptions
        {
            HttpOnly = true,
            Secure = !_env.IsDevelopment() || Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            IsEssential = true,
            MaxAge = TimeSpan.FromMinutes(minutos),
            Path = "/"
        });
    }

    // Genera un código de 6 dígitos con números aleatorios
    // criptográficos (se admiten ceros a la izquierda, ej. "042781"),
    // invalida los códigos anteriores sin usar del usuario, guarda
    // SOLO el hash SHA256 y lo envía por correo. NUNCA devuelve el
    // código en ninguna respuesta de la API.
    private async Task<bool> GenerarYEnviarCodigoAsync(Usuario usuario)
    {
        // Invalida los códigos anteriores sin usar: solo el último
        // código generado sirve. Se hace cargando y marcando (no con
        // ExecuteUpdate) para que funcione con cualquier proveedor,
        // incluido el InMemory de las pruebas.
        var previos = await _db.VerificacionesCorreo
            .Where(v => v.UsuarioId == usuario.Id && !v.Usado)
            .ToListAsync();
        foreach (var previo in previos) previo.Usado = true;

        var codigo = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var ahora = DateTime.UtcNow;
        _db.VerificacionesCorreo.Add(new VerificacionCorreo
        {
            UsuarioId = usuario.Id,
            CodigoHash = HashCodigo(codigo),
            Proposito = "Registro",
            FechaCreacion = ahora,
            FechaExpiracion = ahora.AddMinutes(CodigoDuracionMinutos),
            Intentos = 0,
            Usado = false
        });
        await _db.SaveChangesAsync();

        return await _email.EnviarCodigoVerificacionAsync(
            usuario.CorreoInstitucional, usuario.NombreCompleto, codigo);
    }

    // Hash SHA256 del código, en hexadecimal minúscula (64 caracteres).
    private static string HashCodigo(string codigo) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(codigo))).ToLowerInvariant();
}
