using System.ComponentModel.DataAnnotations;

namespace CardiRaite.Api.Models;

// Reserva de un lugar (o varios) en un viaje.
// El control de cupo se hace en ReservasController con transacción.
public class Reserva
{
    public int Id { get; set; }

    public int ViajeId { get; set; }
    public Viaje Viaje { get; set; } = null!;

    public int PasajeroId { get; set; }
    public Usuario Pasajero { get; set; } = null!;

    // Lugares que reserva esta persona. Por defecto 1.
    [Range(1, 10)]
    public int CantidadLugares { get; set; } = 1;

    public EstadoReserva Estado { get; set; } = EstadoReserva.Solicitada;

    public DateTime FechaReserva { get; set; } = DateTime.UtcNow;
}
