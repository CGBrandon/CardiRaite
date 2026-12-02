using System.ComponentModel.DataAnnotations;

namespace CardiRaite.Api.Models;

// Vehículo de un conductor. Un alumno puede tener más de uno,
// pero publica cada viaje con un solo vehículo.
public class Vehiculo
{
    public int Id { get; set; }

    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;

    [Required, MaxLength(50)]
    public string Marca { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string Modelo { get; set; } = string.Empty;

    [Range(1980, 2030)]
    public int Anio { get; set; }

    [Required, MaxLength(30)]
    public string Color { get; set; } = string.Empty;

    [Required, MaxLength(15)]
    public string Placas { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string TarjetaCirculacion { get; set; } = string.Empty;

    // Número de asientos PARA PASAJEROS (sin contar al conductor).
    // Es el tope de LugaresTotales de sus viajes.
    [Range(1, 15)]
    public int AsientosPasajeros { get; set; }

    public bool Activo { get; set; } = true;

    public ICollection<Viaje> Viajes { get; set; } = new List<Viaje>();
}
