using System.ComponentModel.DataAnnotations;

namespace CardiRaite.Api.Models;

// Ruta que un alumno guarda como favorita para buscarla rápido
// (por ejemplo, su casa al campus). Un usuario no puede guardar
// dos veces la misma combinación de origen y destino.
public class RutaFavorita
{
    public int Id { get; set; }

    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;

    [Required, MaxLength(150)]
    public string Origen { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string Destino { get; set; } = string.Empty;
}
