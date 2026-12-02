using System.Security.Claims;
using CardiRaite.Api.Data;
using CardiRaite.Api.Dtos;
using CardiRaite.Api.Hubs;
using CardiRaite.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CardiRaite.Api.Controllers;

// Chat de un viaje: solo el conductor y los pasajeros con reserva
// Solicitada o Activa en ese viaje pueden leer y escribir.
// Nunca se devuelven teléfonos en los mensajes.
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "UsuarioNoAdministrador")]
public class MensajesController : ControllerBase
{
    private readonly CardiRaiteDbContext _db;
    private readonly IHubContext<CardiRaiteHub> _hub;
    public MensajesController(CardiRaiteDbContext db, IHubContext<CardiRaiteHub> hub)
    {
        _db = db;
        _hub = hub;
    }
    private int MiId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // ¿Puedo participar en el chat de este viaje?
    // Sí si soy el conductor o si tengo una reserva Solicitada o Activa.
    private async Task<bool> SoyParticipanteAsync(int viajeId)
    {
        var viaje = await _db.Viajes.FindAsync(viajeId);
        if (viaje == null) return false;
        if (viaje.ConductorId == MiId) return true;
        return await _db.Reservas.AnyAsync(r => r.ViajeId == viajeId && r.PasajeroId == MiId
            && (r.Estado == EstadoReserva.Solicitada || r.Estado == EstadoReserva.Activa));
    }

    // GET api/mensajes/viaje/5 — Mensajes del viaje, ordenados por fecha.
    [HttpGet("viaje/{viajeId:int}")]
    public async Task<IActionResult> PorViaje(int viajeId)
    {
        var viaje = await _db.Viajes.FindAsync(viajeId);
        if (viaje == null) return NotFound("Viaje no encontrado.");
        if (!await SoyParticipanteAsync(viajeId)) return Forbid();

        var lista = await _db.Mensajes
            .Include(m => m.Remitente)
            .Where(m => m.ViajeId == viajeId)
            .OrderByDescending(m => m.Fecha)
            .Take(200)
            .OrderBy(m => m.Fecha)
            .Select(m => new MensajeDto(
                m.Id, m.RemitenteId, m.Remitente.NombreCompleto,
                m.Texto, m.Fecha, m.RemitenteId == MiId, m.Remitente.FotoPerfilUrl,
                m.Remitente.Carrera))
            .ToListAsync();
        return Ok(lista);
    }

    // POST api/mensajes — Escribir un mensaje en el chat de un viaje.
    [HttpPost]
    public async Task<IActionResult> Crear(CrearMensajeDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Texto))
            return BadRequest("El mensaje no puede estar vacío.");
        var texto = dto.Texto.Trim();
        if (texto.Length > 1000)
            return BadRequest("El mensaje no puede tener más de 1000 caracteres.");

        var viaje = await _db.Viajes.FindAsync(dto.ViajeId);
        if (viaje == null) return NotFound("Viaje no encontrado.");
        if (!await SoyParticipanteAsync(dto.ViajeId)) return Forbid();

        // Si el mensaje se refiere a una reserva, esa reserva debe ser
        // de este viaje y del remitente (o de cualquier pasajero si
        // quien escribe es el conductor).
        if (dto.ReservaId.HasValue)
        {
            var reserva = await _db.Reservas.FindAsync(dto.ReservaId.Value);
            if (reserva == null || reserva.ViajeId != dto.ViajeId)
                return BadRequest("Esa reserva no pertenece a este viaje.");
            if (viaje.ConductorId != MiId && reserva.PasajeroId != MiId)
                return BadRequest("Esa reserva no es tuya.");
        }

        var mensaje = new Mensaje
        {
            ViajeId = dto.ViajeId,
            ReservaId = dto.ReservaId,
            RemitenteId = MiId,
            Texto = texto
        };
        _db.Mensajes.Add(mensaje);
        await _db.SaveChangesAsync();

        var remitente = await _db.Usuarios.FindAsync(MiId);
        var dtoRespuesta = new MensajeDto(mensaje.Id, MiId, remitente!.NombreCompleto,
            mensaje.Texto, mensaje.Fecha, true, remitente.FotoPerfilUrl, remitente.Carrera);
        // Tiempo real: el mensaje llega al instante a todos los que
        // están en el chat de este viaje (grupo viaje-{id}).
        // Se manda como objeto con viajeId, porque el MensajeDto
        // no lo incluye y el frontend lo necesita para saber a qué
        // chat llegó el mensaje (y si debe mostrarlo o avisar).
        await _hub.Clients.Group($"viaje-{dto.ViajeId}").SendAsync("MensajeNuevo", new
        {
            id = dtoRespuesta.Id,
            remitenteId = dtoRespuesta.RemitenteId,
            remitenteNombre = dtoRespuesta.RemitenteNombre,
            remitenteFotoUrl = dtoRespuesta.RemitenteFotoUrl,
            remitenteCarrera = dtoRespuesta.RemitenteCarrera,
            texto = dtoRespuesta.Texto,
            fecha = dtoRespuesta.Fecha,
            viajeId = dto.ViajeId
        });
        return CreatedAtAction(nameof(PorViaje), new { viajeId = dto.ViajeId }, dtoRespuesta);
    }
}
