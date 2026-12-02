namespace CardiRaite.Api.Dtos;

// Verificaciones que se muestran en el perfil público de un usuario.
// No incluyen datos sensibles: solo dicen si el dato existe o no.
public record VerificacionesDto(
    bool CorreoInstitucional, // Su correo termina en uttt.edu.mx
    bool Licencia,            // Tiene licencia vigente registrada
    bool Pase,                // Tiene número de pase de estacionamiento
    bool ConductorAprobado);  // El admin lo aprobó como conductor

// Una reseña recibida, resumida para el perfil público.
public record ResenaResumenDto(
    int Puntuacion,
    string? Comentario,
    string NombreCalificador,
    DateTime Fecha);

// Actualización de perfil del usuario autenticado.
public record ActualizarPerfilDto(
    string? NombreCompleto,
    string? Telefono,
    string? Carrera,
    string? FotoPerfilUrl,
    string? ContactoEmergencia);
