using System.Security.Claims;
using CardiRaite.Api.Data;
using CardiRaite.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CardiRaite.Api.Hubs;

// Hub de tiempo real de Cardi Raite (SignalR, incluido en ASP.NET Core,
// sin paquetes extra). El frontend se conecta con la cookie HttpOnly de
// sesión y el servidor la valida igual que cualquier petición protegida
// (ver Program.cs, OnMessageReceived).
//
// Grupos:
// - "usuario-{id}": grupo personal de cada alumno. Se une al conectar
//   y ahí recibe sus avisos (NotificacionNueva) y los cambios de sus
//   reservas (ReservaNueva / ReservaActualizada).
// - "viaje-{id}": chat y cambios de un viaje. Solo puede unirse quien
//   es el conductor del viaje o tiene una reserva Solicitada o Activa
//   en él; cualquier otro recibe un error y no entra.
//
// Eventos que emite el servidor:
// - "MensajeNuevo" (grupo viaje-{id}): un mensaje nuevo del chat.
// - "ReservaNueva" (usuario-{conductorId}): un pasajero pidió lugar.
// - "ReservaActualizada" (usuario-{conductorId} y usuario-{pasajeroId}):
//   la reserva fue aceptada, rechazada o cancelada.
// - "ViajeActualizado" (grupo viaje-{id}): el conductor editó o
//   canceló el viaje.
// - "NotificacionNueva" (usuario-{destinatario}): un aviso nuevo
//   (la misma notificación que se guarda en la tabla Notificaciones).
[Authorize]
public class CardiRaiteHub : Hub
{
    private readonly CardiRaiteDbContext _db;
    public CardiRaiteHub(CardiRaiteDbContext db) => _db = db;

    private int MiId => int.Parse(Context.User!.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public override async Task OnConnectedAsync()
    {
        // Grupo personal: ahí llegan mis avisos aunque no tenga
        // ningún chat abierto.
        await Groups.AddToGroupAsync(Context.ConnectionId, $"usuario-{MiId}");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? excepcion)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"usuario-{MiId}");
        await base.OnDisconnectedAsync(excepcion);
    }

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

    // Unirse al grupo de un viaje (chat + cambios del viaje).
    public async Task UnirseViaje(int viajeId)
    {
        if (!await SoyParticipanteAsync(viajeId))
            throw new HubException("No puedes unirte al chat de este viaje.");
        await Groups.AddToGroupAsync(Context.ConnectionId, $"viaje-{viajeId}");
    }

    public async Task SalirViaje(int viajeId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"viaje-{viajeId}");
    }
}
