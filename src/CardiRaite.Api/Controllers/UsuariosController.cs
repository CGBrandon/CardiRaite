using System.Security.Claims;
using CardiRaite.Api.Data;
using CardiRaite.Api.Dtos;
using CardiRaite.Api.Models;
using CardiRaite.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CardiRaite.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsuariosController : ControllerBase
{
    private readonly CardiRaiteDbContext _db;
    private readonly IWebHostEnvironment _env;
    public UsuariosController(CardiRaiteDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    // Lee el id del usuario desde el token JWT.
    protected int MiId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // Promedio de calificaciones recibidas (0 si no tiene).
    protected async Task<double> PromedioAsync(int usuarioId)
    {
        var lista = await _db.Calificaciones.Where(c => c.CalificadoId == usuarioId)
            .Select(c => c.Puntuacion).ToListAsync();
        return lista.Count == 0 ? 0 : Math.Round(lista.Average(), 1);
    }

    // GET api/usuarios/yo — Mi perfil.
    [HttpGet("yo")]
    public async Task<IActionResult> Yo()
    {
        var u = await _db.Usuarios.FindAsync(MiId);
        if (u == null) return NotFound();
        return Ok(new UsuarioDto(u.Id, u.NombreCompleto, u.Matricula, u.CorreoInstitucional,
            u.Telefono, u.FotoPerfilUrl, u.ContactoEmergencia, u.Rol, u.EstadoConductor,
            u.Suspendido, await PromedioAsync(u.Id), u.Carrera, u.CorreoVerificado,
            u.LicenciaVigente, u.NumeroPaseEstacionamiento));
    }

    // GET api/usuarios/5 — Perfil público mínimo de otro usuario.
    [HttpGet("{id:int}")]
    public async Task<IActionResult> PorId(int id)
    {
        var u = await _db.Usuarios.FindAsync(id);
        if (u == null) return NotFound();
        return Ok(new
        {
            id = u.Id,
            nombre = u.NombreCompleto,
            fotoPerfilUrl = u.FotoPerfilUrl,
            rol = u.Rol,
            estadoConductor = u.EstadoConductor,
            carrera = u.Carrera,
            promedioCalificacion = await PromedioAsync(u.Id),
            correoVerificado = u.CorreoVerificado
        });
    }

    // GET api/usuarios/5/perfil — Perfil público resumido.
    // NO devuelve correo, matrícula ni teléfono: solo lo que
    // un pasajero necesita para confiar en un conductor.
    [HttpGet("{id:int}/perfil")]
    public async Task<IActionResult> Perfil(int id)
    {
        var u = await _db.Usuarios.FindAsync(id);
        if (u == null) return NotFound();
        var totalResenas = await _db.Calificaciones.CountAsync(c => c.CalificadoId == id);
        var totalViajes = await _db.Viajes.CountAsync(v => v.ConductorId == id);
        return Ok(new
        {
            id = u.Id,
            nombre = u.NombreCompleto,
            fotoPerfilUrl = u.FotoPerfilUrl,
            rol = u.Rol,
            carrera = u.Carrera,
            promedio = await PerfilHelper.PromedioAsync(_db, id),
            totalResenas,
            totalViajesComoConductor = totalViajes,
            verificaciones = PerfilHelper.Verificaciones(u),
            resenas = await PerfilHelper.ResenasRecientesAsync(_db, id)
        });
    }

    // PUT api/usuarios/yo — Actualizar nombre, teléfono, carrera,
    // foto y contacto de emergencia.
    [HttpPut("yo")]
    [Authorize(Policy = "UsuarioNoAdministrador")]
    public async Task<IActionResult> Actualizar([FromBody] ActualizarPerfilDto dto)
    {
        var u = await _db.Usuarios.FindAsync(MiId);
        if (u == null) return NotFound();
        if (!string.IsNullOrWhiteSpace(dto.NombreCompleto)) u.NombreCompleto = dto.NombreCompleto.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Telefono)) u.Telefono = dto.Telefono.Trim();
        if (dto.Carrera != null) u.Carrera = string.IsNullOrWhiteSpace(dto.Carrera) ? null : dto.Carrera.Trim();
        // La foto solo se cambia con POST /api/usuarios/yo/foto.
        // Se ignora cualquier URL enviada manualmente por el cliente.
        u.ContactoEmergencia = string.IsNullOrWhiteSpace(dto.ContactoEmergencia) ? null : dto.ContactoEmergencia.Trim();
        await _db.SaveChangesAsync();
        return Ok(new { mensaje = "Perfil actualizado." });
    }

    // POST api/usuarios/yo/foto — Subir mi foto de perfil.
    // multipart/form-data, campo "foto". Solo JPEG, PNG o WebP,
    // máximo 2 MB. Se verifica la extensión Y los magic bytes del
    // archivo (el Content-Type que manda el cliente no se confía).
    // El nombre del archivo lo genera el servidor: nunca se usa el
    // nombre original, así no hay path traversal ni choques.
    // Cada subida usa un guid corto nuevo para que el navegador no
    // muestre la foto vieja cacheada.
    [HttpPost("yo/foto")]
    [Authorize(Policy = "UsuarioNoAdministrador")]
    [EnableRateLimiting("uploads")]
    public async Task<IActionResult> SubirFoto(IFormFile? foto)
    {
        if (foto == null || foto.Length == 0)
            return BadRequest("Debes elegir una imagen para tu foto de perfil.");

        const long maxBytes = 2 * 1024 * 1024;
        if (foto.Length > maxBytes)
            return BadRequest("La foto no puede pesar más de 2 MB. Elige una imagen más pequeña.");

        var extension = Path.GetExtension(foto.FileName).ToLowerInvariant();
        var extensionesValidas = new[] { ".jpg", ".jpeg", ".png", ".webp" };
        if (!extensionesValidas.Contains(extension))
            return BadRequest("La foto debe ser JPG, PNG o WebP.");

        // Magic bytes: JPEG = FF D8 FF, PNG = 89 50 4E 47 0D 0A 1A 0A,
        // WebP = "RIFF" .... "WEBP" (bytes 0-3 y 8-11).
        using var memoria = new MemoryStream();
        await foto.CopyToAsync(memoria);
        var bytes = memoria.ToArray();
        var esValida = extension switch
        {
            ".jpg" or ".jpeg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            ".png" => bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
                && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A,
            ".webp" => bytes.Length >= 12 && bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F'
                && bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P',
            _ => false
        };
        if (!esValida)
            return BadRequest("El archivo no es una imagen válida (JPG, PNG o WebP).");

        var usuario = await _db.Usuarios.FindAsync(MiId);
        if (usuario == null) return NotFound();

        var carpeta = Path.Combine(_env.WebRootPath, "uploads", "perfiles");
        Directory.CreateDirectory(carpeta);

        var nombre = $"{MiId}_{Guid.NewGuid().ToString("N")[..8]}{extension}";
        var ruta = Path.Combine(carpeta, nombre);
        await System.IO.File.WriteAllBytesAsync(ruta, bytes);

        // Borra la foto anterior del usuario, si tenía una.
        BorrarArchivoFoto(usuario.FotoPerfilUrl, carpeta);

        usuario.FotoPerfilUrl = $"/uploads/perfiles/{nombre}";
        await _db.SaveChangesAsync();
        return Ok(new { fotoUrl = usuario.FotoPerfilUrl });
    }

    // DELETE api/usuarios/yo/foto — Quitar mi foto de perfil.
    // Solo afecta al usuario del token: no recibe ningún id.
    [HttpDelete("yo/foto")]
    [Authorize(Policy = "UsuarioNoAdministrador")]
    public async Task<IActionResult> QuitarFoto()
    {
        var usuario = await _db.Usuarios.FindAsync(MiId);
        if (usuario == null) return NotFound();
        var carpeta = Path.Combine(_env.WebRootPath, "uploads", "perfiles");
        BorrarArchivoFoto(usuario.FotoPerfilUrl, carpeta);
        usuario.FotoPerfilUrl = null;
        await _db.SaveChangesAsync();
        return Ok(new { mensaje = "Foto de perfil eliminada." });
    }

    // Borra el archivo de una foto anterior, solo si vive dentro de
    // la carpeta de perfiles (nunca se borra nada fuera de ahí).
    private static void BorrarArchivoFoto(string? fotoUrl, string carpeta)
    {
        if (string.IsNullOrWhiteSpace(fotoUrl)) return;
        if (!fotoUrl.StartsWith("/uploads/perfiles/", StringComparison.OrdinalIgnoreCase)) return;
        var nombre = Path.GetFileName(fotoUrl);
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Contains('/') || nombre.Contains('\\')) return;
        var ruta = Path.Combine(carpeta, nombre);
        if (System.IO.File.Exists(ruta)) System.IO.File.Delete(ruta);
    }
}
