using CardiRaite.Api.Data;
using CardiRaite.Api.Dtos;
using CardiRaite.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CardiRaite.Api.Services;

// Ayudas para armar el perfil público de un usuario.
// Se usa igual en el detalle del viaje y en GET /api/usuarios/{id}/perfil,
// para que las verificaciones y las reseñas se vean igual en los dos lados.
public static class PerfilHelper
{
    // Verificaciones: solo se dice si el dato existe, nunca se muestra el dato.
    public static VerificacionesDto Verificaciones(Usuario u) => new(
        CorreoInstitucional: u.CorreoInstitucional.EndsWith("uttt.edu.mx", StringComparison.OrdinalIgnoreCase),
        Licencia: !string.IsNullOrWhiteSpace(u.LicenciaVigente),
        Pase: !string.IsNullOrWhiteSpace(u.NumeroPaseEstacionamiento),
        ConductorAprobado: u.EstadoConductor == EstadoConductor.Aprobado);

    // Últimas 5 reseñas que recibió este usuario.
    public static async Task<List<ResenaResumenDto>> ResenasRecientesAsync(CardiRaiteDbContext db, int usuarioId)
    {
        return await db.Calificaciones
            .Include(c => c.Calificador)
            .Where(c => c.CalificadoId == usuarioId)
            .OrderByDescending(c => c.Fecha)
            .Take(5)
            .Select(c => new ResenaResumenDto(
                c.Puntuacion, c.Comentario, c.Calificador.NombreCompleto, c.Fecha))
            .ToListAsync();
    }

    // Promedio de calificaciones recibidas, redondeado a 1 decimal (0 si no tiene).
    public static async Task<double> PromedioAsync(CardiRaiteDbContext db, int usuarioId)
    {
        var promedio = await db.Calificaciones
            .Where(c => c.CalificadoId == usuarioId)
            .Select(c => (double?)c.Puntuacion)
            .AverageAsync();
        return Math.Round(promedio ?? 0, 1);
    }
}
