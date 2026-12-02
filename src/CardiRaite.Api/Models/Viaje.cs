using System.ComponentModel.DataAnnotations;

namespace CardiRaite.Api.Models;

// Un viaje compartido. Uno de sus extremos es siempre el campus UTTT
// (se valida en el controlador) y el otro es la localidad del alumno.
public class Viaje
{
    public int Id { get; set; }

    public int ConductorId { get; set; }
    public Usuario Conductor { get; set; } = null!;

    public int VehiculoId { get; set; }
    public Vehiculo Vehiculo { get; set; } = null!;

    [Required, MaxLength(150)]
    public string Origen { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string Destino { get; set; } = string.Empty;

    public DateTime FechaHoraSalida { get; set; }

    // Aportación por pasajero. NO es un pago en línea: el cobro se hace
    // en efectivo o por transferencia entre las partes (exclusión del PDF).
    [Range(0, 1000)]
    public decimal Aportacion { get; set; }

    // Capacidad total (normalmente = AsientosPasajeros del vehículo).
    public int LugaresTotales { get; set; }

    // Lugares que quedan libres. Se actualiza solo dentro de una
    // transacción al reservar/cancelar. NUNCA debe ser negativo.
    public int LugaresDisponibles { get; set; }

    public TipoViaje Tipo { get; set; } = TipoViaje.Unico;

    // Para viajes recurrentes: días de la semana en que se repite,
    // guardados como texto simple, ej. "Lunes,Martes,Miercoles,Jueves,Viernes".
    // Cada salida concreta se modela como su propio Viaje (con su fecha),
    // o como un Viaje con esta lista + FechaFinRecurrencia.
    // Decisión: se guarda la lista aquí y la app puede generar las
    // salidas futuras a partir de ella; no se inventa un calendario aparte.
    [MaxLength(200)]
    public string? DiasRecurrentes { get; set; }

    public DateTime? FechaFinRecurrencia { get; set; }

    public EstadoViaje Estado { get; set; } = EstadoViaje.Publicado;

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    // Concurrencia optimista: EF Core usa este campo para detectar
    // que dos personas reservaron el último lugar al mismo tiempo.
    // Si cambia entre leer y guardar, se lanza DbUpdateConcurrencyException.
    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<Reserva> Reservas { get; set; } = new List<Reserva>();
}
