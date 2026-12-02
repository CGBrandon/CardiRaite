using System.Security.Claims;
using CardiRaite.Api.Data;
using CardiRaite.Api.Dtos;
using CardiRaite.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardiRaite.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CalificacionesController : ControllerBase
{
    private readonly CardiRaiteDbContext _db;
    public CalificacionesController(CardiRaiteDbContext db) => _db = db;
    private int MiId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // POST api/calificaciones — Calificación mutua de 1 a 5.
    // Solo se puede calificar a alguien de un viaje en el que
    // participaste (como conductor o con reserva activa/completada).
    [HttpPost]
    [Authorize(Policy = "UsuarioNoAdministrador")]
    public async Task<IActionResult> Crear(CrearCalificacionDto dto)
    {
        if (dto.Puntuacion < 1 || dto.Puntuacion > 5)
            return BadRequest("La puntuación debe ser de 1 a 5.");
        if (dto.CalificadoId == MiId) return BadRequest("No puedes calificarte a ti mismo.");

        var viaje = await _db.Viajes.Include(v => v.Reservas)
            .FirstOrDefaultAsync(v => v.Id == dto.ViajeId);
        if (viaje == null) return NotFound("Viaje no encontrado.");
        var participe = viaje.ConductorId == MiId
            || viaje.Reservas.Any(r => r.PasajeroId == MiId && (r.Estado == EstadoReserva.Activa || r.Estado == EstadoReserva.Completada));
        var calificadoParticipo = viaje.ConductorId == dto.CalificadoId
            || viaje.Reservas.Any(r => r.PasajeroId == dto.CalificadoId && (r.Estado == EstadoReserva.Activa || r.Estado == EstadoReserva.Completada));
        if (!participe || !calificadoParticipo)
            return BadRequest("Solo puedes calificar a personas de tus viajes.");

        if (await _db.Calificaciones.AnyAsync(c => c.ViajeId == dto.ViajeId
            && c.CalificadorId == MiId && c.CalificadoId == dto.CalificadoId))
            return BadRequest("Ya calificaste a esta persona en este viaje.");

        _db.Calificaciones.Add(new Calificacion
        {
            ViajeId = dto.ViajeId, CalificadorId = MiId, CalificadoId = dto.CalificadoId,
            Puntuacion = dto.Puntuacion, Comentario = dto.Comentario
        });
        await _db.SaveChangesAsync();
        return Ok(new { mensaje = "Gracias por tu calificación." });
    }

    // GET api/calificaciones/usuario/5 — Promedio y comentarios recibidos.
    [HttpGet("usuario/{id:int}")]
    public async Task<IActionResult> PorUsuario(int id)
    {
        var lista = await _db.Calificaciones.Include(c => c.Calificador)
            .Where(c => c.CalificadoId == id)
            .Select(c => new { c.Puntuacion, c.Comentario, c.Fecha, Calificador = c.Calificador.NombreCompleto })
            .ToListAsync();
        var promedio = lista.Count == 0 ? 0 : Math.Round(lista.Average(c => c.Puntuacion), 1);
        return Ok(new { promedio, total = lista.Count, calificaciones = lista });
    }
}
