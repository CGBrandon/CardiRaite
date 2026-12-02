namespace CardiRaite.Api.Models;

// Roles: un alumno nace como Pasajero y se vuelve Conductor
// al registrar vehículo y ser aprobado por el admin (sin perder su rol de pasajero).
// En la base guardamos el rol más alto que tiene: Pasajero, Conductor o Administrador.
public enum RolUsuario
{
    Pasajero = 0,
    Conductor = 1,
    Administrador = 2
}

// Estado de la solicitud para ser conductor.
public enum EstadoConductor
{
    SinSolicitud = 0, // Nunca ha registrado vehículo
    Pendiente = 1,    // Registró vehículo, espera validación del admin
    Aprobado = 2,     // Puede publicar viajes
    Rechazado = 3     // El admin no aprobó la documentación
}

public enum TipoViaje
{
    Unico = 0,
    Recurrente = 1 // Ej. lunes a viernes a la misma hora
}

public enum EstadoViaje
{
    Publicado = 0,
    Completo = 1,   // Ya salió / ya no acepta reservas
    Cancelado = 2   // Lo canceló el conductor
}

public enum EstadoReserva
{
    Activa = 0,
    Cancelada = 1,
    Completada = 2, // El viaje terminó
    Solicitada = 3, // El pasajero pidió el lugar y espera que el conductor lo acepte
    Rechazada = 4   // El conductor no aceptó la solicitud
}

public enum EstadoReporte
{
    Pendiente = 0,
    EnRevision = 1,
    Resuelto = 2,
    Desestimado = 3
}

public enum TipoNotificacion
{
    ReservaRecibida = 0,
    ReservaConfirmada = 1,
    ReservaCancelada = 2,
    ViajeCancelado = 3,
    ConductorAprobado = 4,
    ConductorRechazado = 5,
    ReporteActualizado = 6,
    General = 7,
    ReservaRechazada = 8 // El conductor rechazó una solicitud de reserva
}
