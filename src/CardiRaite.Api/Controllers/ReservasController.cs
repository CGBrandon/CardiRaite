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

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "UsuarioNoAdministrador")]
public class ReservasController : ControllerBase
{
    private readonly CardiRaiteDbContext _db;
    private readonly IHubContext<CardiRaiteHub> _hub;
    public ReservasController(CardiRaiteDbContext db, IHubContext<CardiRaiteHub> hub)
    {
        _db = db;
        _hub = hub;
    }
    private int MiId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // Tiempo real: avisa a conductor y pasajero que una reserva cambió.
    private async Task EmitirReservaAsync(string evento, int reservaId, int viajeId, int pasajeroId, int conductorId, string estado)
    {
        var datos = new { reservaId, viajeId, pasajeroId, estado };
        await _hub.Clients.Group($"usuario-{conductorId}").SendAsync(evento, datos);
        await _hub.Clients.Group($"usuario-{pasajeroId}").SendAsync(evento, datos);
    }

    // Aviso en tiempo real (la notificación ya quedó guardada en la
    // tabla Notificaciones por el código de cada acción).
    private async Task AvisarTiempoRealAsync(int usuarioId, string titulo, string mensaje, int? viajeId)
    {
        await _hub.Clients.Group($"usuario-{usuarioId}").SendAsync("NotificacionNueva",
            new { titulo, mensaje, viajeId });
    }

    // GET api/reservas/mis-reservas
    [HttpGet("mis-reservas")]
    public async Task<IActionResult> MisReservas()
    {
        var lista = await _db.Reservas
            .Include(r => r.Viaje).ThenInclude(v => v.Conductor)
            .Where(r => r.PasajeroId == MiId)
            .OrderByDescending(r => r.FechaReserva)
            .Take(200)
            .Select(r => new ReservaDto(r.Id, r.ViajeId, r.Viaje.Origen, r.Viaje.Destino,
                r.Viaje.FechaHoraSalida, r.Viaje.Conductor.NombreCompleto,
                r.CantidadLugares, r.Estado, r.FechaReserva))
            .ToListAsync();
        return Ok(lista);
    }

    // GET api/reservas/viaje/5 — Reservas de un viaje (solo su conductor).
    [HttpGet("viaje/{viajeId:int}")]
    public async Task<IActionResult> PorViaje(int viajeId)
    {
        var viaje = await _db.Viajes.FindAsync(viajeId);
        if (viaje == null) return NotFound();
        if (viaje.ConductorId != MiId) return Forbid();
        // No exponer datos personales de solicitudes ya rechazadas o
        // canceladas; el conductor solo necesita ver reservas vigentes.
        var lista = await _db.Reservas.Include(r => r.Pasajero)
            .Where(r => r.ViajeId == viajeId
                && (r.Estado == EstadoReserva.Solicitada || r.Estado == EstadoReserva.Activa))
            .Select(r => new { r.Id, r.PasajeroId, r.Pasajero.NombreCompleto, r.Pasajero.Matricula, r.Pasajero.Carrera, r.Pasajero.Telefono, r.CantidadLugares, r.Estado })
            .ToListAsync();
        return Ok(lista);
    }

    // POST api/reservas — AQUÍ ESTÁ EL CONTROL DE CUPO.
    // Reglas: nunca reservar más lugares de los disponibles y nunca
    // dejar LugaresDisponibles en negativo, aunque dos personas
    // reserven el último lugar al mismo tiempo.
    // Cómo se logra: transacción + RowVersion del viaje.
    // Si otro usuario cambió el viaje entre leer y guardar, EF Core
    // lanza DbUpdateConcurrencyException y devolvemos 409 para reintentar.
    // La reserva nace como Solicitada: el lugar queda apartado
    // (se descuenta de LugaresDisponibles) pero el viaje solo es
    // firme cuando el conductor la acepta (POST /api/reservas/{id}/aceptar).
    [HttpPost]
    public async Task<IActionResult> Crear(CrearReservaDto dto)
    {
        if (dto.CantidadLugares < 1) return BadRequest("Debes reservar al menos 1 lugar.");

        IActionResult? error = null;
        Reserva? reservaCreada = null;
        Viaje? viajeReservado = null;

        var strategy = _db.Database.CreateExecutionStrategy();
        try
        {
            await strategy.ExecuteAsync(async () =>
            {
                _db.ChangeTracker.Clear();
                await using var transaccion = await _db.Database.BeginTransactionAsync();

                // 1 reserva por pasajero y viaje (cuenta Solicitada y Activa,
                // para que no se pueda pedir el mismo lugar dos veces).
                if (await _db.Reservas.AnyAsync(r => r.ViajeId == dto.ViajeId && r.PasajeroId == MiId
                    && (r.Estado == EstadoReserva.Solicitada || r.Estado == EstadoReserva.Activa)))
                {
                    error = BadRequest("Ya tienes una reserva en este viaje.");
                    return;
                }

                var viaje = await _db.Viajes.FirstOrDefaultAsync(v => v.Id == dto.ViajeId);
                if (viaje == null) { error = NotFound("Viaje no encontrado."); return; }
                if (viaje.Estado != EstadoViaje.Publicado) { error = BadRequest("Ese viaje ya no acepta reservas."); return; }
                if (viaje.FechaHoraSalida <= DateTime.UtcNow) { error = BadRequest("Ese viaje ya salió."); return; }
                if (viaje.ConductorId == MiId) { error = BadRequest("No puedes reservar tu propio viaje."); return; }

                // Verificación de cupo DENTRO de la transacción.
                if (viaje.LugaresDisponibles < dto.CantidadLugares)
                {
                    error = BadRequest($"Solo quedan {viaje.LugaresDisponibles} lugares disponibles.");
                    return;
                }

                // El lugar se aparta desde la solicitud, aunque falte la aceptación.
                viaje.LugaresDisponibles -= dto.CantidadLugares;
                if (viaje.LugaresDisponibles == 0) viaje.Estado = EstadoViaje.Completo;

                var reserva = new Reserva
                {
                    ViajeId = dto.ViajeId, PasajeroId = MiId,
                    CantidadLugares = dto.CantidadLugares, Estado = EstadoReserva.Solicitada
                };
                _db.Reservas.Add(reserva);

                // Avisar al conductor: tiene una solicitud por revisar.
                _db.Notificaciones.Add(new Notificacion
                {
                    UsuarioId = viaje.ConductorId, ViajeId = viaje.Id,
                    Titulo = "Nueva solicitud de reserva",
                    Mensaje = $"Tienes una solicitud de reserva de {dto.CantidadLugares} lugar(es) en {viaje.Origen} → {viaje.Destino}. Revísala para aceptarla o rechazarla.",
                    Tipo = TipoNotificacion.ReservaRecibida
                });

                await _db.SaveChangesAsync();
                await transaccion.CommitAsync();

                reservaCreada = reserva;
                viajeReservado = viaje;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            // Otro usuario ganó el último lugar: reintentar.
            return Conflict("Ese lugar se acaba de ocupar. Vuelve a buscar viajes.");
        }

        if (error != null) return error;

        // Tiempo real: el conductor ve la solicitud al instante (solo tras confirmar commit).
        await EmitirReservaAsync("ReservaNueva", reservaCreada!.Id, viajeReservado!.Id, MiId, viajeReservado.ConductorId, "Solicitada");
        await AvisarTiempoRealAsync(viajeReservado.ConductorId, "Nueva solicitud de reserva",
            $"Tienes una solicitud de reserva de {dto.CantidadLugares} lugar(es) en {viajeReservado.Origen} → {viajeReservado.Destino}. Revísala para aceptarla o rechazarla.",
            viajeReservado.Id);
        return CreatedAtAction(nameof(MisReservas), new { }, new { reservaCreada.Id, mensaje = "Solicitud enviada. El conductor debe aceptarla." });
    }

    // POST api/reservas/5/aceptar — Solo el conductor del viaje.
    // La solicitud pasa de Solicitada a Activa y se avisa al pasajero.
    [HttpPost("{id:int}/aceptar")]
    public async Task<IActionResult> Aceptar(int id)
    {
        var reserva = await _db.Reservas.Include(r => r.Viaje)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (reserva == null) return NotFound("Reserva no encontrada.");
        if (reserva.Viaje.ConductorId != MiId) return Forbid();
        if (reserva.Viaje.Estado == EstadoViaje.Cancelado)
            return BadRequest("Este viaje ya fue cancelado.");
        if (reserva.Viaje.FechaHoraSalida <= DateTime.UtcNow)
            return BadRequest("Ese viaje ya salió.");
        if (reserva.Estado != EstadoReserva.Solicitada)
            return BadRequest("Solo se pueden aceptar reservas en estado Solicitada.");

        reserva.Estado = EstadoReserva.Activa;

        _db.Notificaciones.Add(new Notificacion
        {
            UsuarioId = reserva.PasajeroId, ViajeId = reserva.ViajeId,
            Titulo = "Reserva confirmada",
            Mensaje = $"El conductor aceptó tu reserva de {reserva.CantidadLugares} lugar(es) en {reserva.Viaje.Origen} → {reserva.Viaje.Destino}.",
            Tipo = TipoNotificacion.ReservaConfirmada
        });

        await _db.SaveChangesAsync();
        // Tiempo real: el pasajero se entera al instante.
        await EmitirReservaAsync("ReservaActualizada", reserva.Id, reserva.ViajeId, reserva.PasajeroId, reserva.Viaje.ConductorId, "Activa");
        await AvisarTiempoRealAsync(reserva.PasajeroId, "Reserva confirmada",
            $"El conductor aceptó tu reserva de {reserva.CantidadLugares} lugar(es) en {reserva.Viaje.Origen} → {reserva.Viaje.Destino}.",
            reserva.ViajeId);
        return Ok(new { mensaje = "Reserva aceptada. El pasajero ya fue avisado." });
    }

    // POST api/reservas/5/rechazar — Solo el conductor del viaje.
    // La solicitud pasa a Rechazada y el lugar apartado vuelve al viaje.
    [HttpPost("{id:int}/rechazar")]
    public async Task<IActionResult> Rechazar(int id)
    {
        IActionResult? error = null;
        Reserva? reservaActualizada = null;

        var strategy = _db.Database.CreateExecutionStrategy();
        try
        {
            await strategy.ExecuteAsync(async () =>
            {
                _db.ChangeTracker.Clear();
                await using var transaccion = await _db.Database.BeginTransactionAsync();

                var reserva = await _db.Reservas.Include(r => r.Viaje)
                    .FirstOrDefaultAsync(r => r.Id == id);
                if (reserva == null) { error = NotFound("Reserva no encontrada."); return; }
                if (reserva.Viaje.ConductorId != MiId) { error = Forbid(); return; }
                if (reserva.Estado != EstadoReserva.Solicitada)
                {
                    error = BadRequest("Solo se pueden rechazar reservas en estado Solicitada.");
                    return;
                }

                reserva.Estado = EstadoReserva.Rechazada;

                // Devolver el lugar apartado.
                reserva.Viaje.LugaresDisponibles += reserva.CantidadLugares;
                if (reserva.Viaje.Estado == EstadoViaje.Completo)
                    reserva.Viaje.Estado = EstadoViaje.Publicado;

                _db.Notificaciones.Add(new Notificacion
                {
                    UsuarioId = reserva.PasajeroId, ViajeId = reserva.ViajeId,
                    Titulo = "Reserva rechazada",
                    Mensaje = $"El conductor rechazó tu solicitud de reserva de {reserva.CantidadLugares} lugar(es) en {reserva.Viaje.Origen} → {reserva.Viaje.Destino}.",
                    Tipo = TipoNotificacion.ReservaRechazada
                });

                await _db.SaveChangesAsync();
                await transaccion.CommitAsync();
                reservaActualizada = reserva;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("Hubo un cambio al mismo tiempo. Inténtalo de nuevo.");
        }

        if (error != null) return error;

        await EmitirReservaAsync("ReservaActualizada", reservaActualizada!.Id, reservaActualizada.ViajeId, reservaActualizada.PasajeroId, reservaActualizada.Viaje.ConductorId, "Rechazada");
        await AvisarTiempoRealAsync(reservaActualizada.PasajeroId, "Reserva rechazada",
            $"El conductor rechazó tu solicitud de reserva de {reservaActualizada.CantidadLugares} lugar(es) en {reservaActualizada.Viaje.Origen} → {reservaActualizada.Viaje.Destino}.",
            reservaActualizada.ViajeId);
        return Ok(new { mensaje = "Reserva rechazada. El lugar volvió a estar disponible." });
    }

    // DELETE api/reservas/5 — Cancelar devuelve el lugar al viaje.
    // Se puede cancelar una reserva Solicitada o Activa.
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Cancelar(int id)
    {
        IActionResult? error = null;
        Reserva? reservaCancelada = null;

        var strategy = _db.Database.CreateExecutionStrategy();
        try
        {
            await strategy.ExecuteAsync(async () =>
            {
                _db.ChangeTracker.Clear();
                await using var transaccion = await _db.Database.BeginTransactionAsync();

                var reserva = await _db.Reservas.Include(r => r.Viaje)
                    .FirstOrDefaultAsync(r => r.Id == id);
                if (reserva == null) { error = NotFound(); return; }
                if (reserva.PasajeroId != MiId) { error = Forbid(); return; }
                if (reserva.Estado != EstadoReserva.Activa && reserva.Estado != EstadoReserva.Solicitada)
                {
                    error = BadRequest("Esa reserva ya no se puede cancelar.");
                    return;
                }

                reserva.Estado = EstadoReserva.Cancelada;
                reserva.Viaje.LugaresDisponibles += reserva.CantidadLugares;
                if (reserva.Viaje.Estado == EstadoViaje.Completo)
                    reserva.Viaje.Estado = EstadoViaje.Publicado;

                _db.Notificaciones.Add(new Notificacion
                {
                    UsuarioId = reserva.Viaje.ConductorId, ViajeId = reserva.ViajeId,
                    Titulo = "Reserva cancelada",
                    Mensaje = $"Un pasajero canceló {reserva.CantidadLugares} lugar(es) en {reserva.Viaje.Origen} → {reserva.Viaje.Destino}.",
                    Tipo = TipoNotificacion.ReservaCancelada
                });

                await _db.SaveChangesAsync();
                await transaccion.CommitAsync();
                reservaCancelada = reserva;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("Hubo un cambio al mismo tiempo. Inténtalo de nuevo.");
        }

        if (error != null) return error;

        await EmitirReservaAsync("ReservaActualizada", reservaCancelada!.Id, reservaCancelada.ViajeId, reservaCancelada.PasajeroId, reservaCancelada.Viaje.ConductorId, "Cancelada");
        await AvisarTiempoRealAsync(reservaCancelada.Viaje.ConductorId, "Reserva cancelada",
            $"Un pasajero canceló {reservaCancelada.CantidadLugares} lugar(es) en {reservaCancelada.Viaje.Origen} → {reservaCancelada.Viaje.Destino}.",
            reservaCancelada.ViajeId);
        return Ok(new { mensaje = "Reserva cancelada. El lugar volvió a estar disponible." });
    }
}
