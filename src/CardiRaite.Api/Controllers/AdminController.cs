using System.Security.Claims;
using CardiRaite.Api.Data;
using CardiRaite.Api.Hubs;
using CardiRaite.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;

namespace CardiRaite.Api.Controllers;

// Panel del personal de la universidad. Todo aquí exige rol Administrador.
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Administrador")]
public class AdminController : ControllerBase
{
    private readonly CardiRaiteDbContext _db;
    private readonly IHubContext<CardiRaiteHub> _hub;
    public AdminController(CardiRaiteDbContext db, IHubContext<CardiRaiteHub> hub)
    {
        _db = db;
        _hub = hub;
    }
    private int MiId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // GET api/admin/estadisticas — Números generales de uso.
    [HttpGet("estadisticas")]
    public async Task<IActionResult> Estadisticas()
    {
        var totalViajes = await _db.Viajes.CountAsync();
        var viajesPublicados = await _db.Viajes.CountAsync(v => v.Estado == EstadoViaje.Publicado);
        var aportacionPromedio = await _db.Viajes
            .Select(v => (decimal?)v.Aportacion)
            .AverageAsync() ?? 0;
        return Ok(new
        {
            totalUsuarios = await _db.Usuarios.CountAsync(),
            totalConductoresAprobados = await _db.Usuarios.CountAsync(u => u.EstadoConductor == EstadoConductor.Aprobado),
            conductoresPendientes = await _db.Usuarios.CountAsync(u => u.EstadoConductor == EstadoConductor.Pendiente),
            totalViajes,
            viajesPublicados,
            totalReservasActivas = await _db.Reservas.CountAsync(r => r.Estado == EstadoReserva.Activa),
            reportesPendientes = await _db.Reportes.CountAsync(r => r.Estado == EstadoReporte.Pendiente),
            cuentasSuspendidas = await _db.Usuarios.CountAsync(u => u.Suspendido),
            aportacionPromedio = Math.Round(aportacionPromedio, 2),
            destinosPopulares = await _db.Viajes.GroupBy(v => v.Destino)
                .Select(g => new { destino = g.Key, viajes = g.Count() })
                .OrderByDescending(g => g.viajes).Take(5).ToListAsync()
        });
    }

    // GET api/admin/usuarios?pagina=1&tamanoPagina=50&buscar=ana
    // Lista paginada y filtrable de usuarios.
    [HttpGet("usuarios")]
    public async Task<IActionResult> Usuarios(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 50,
        [FromQuery] string? buscar = null)
    {
        pagina = Math.Max(pagina, 1);
        tamanoPagina = Math.Clamp(tamanoPagina, 1, 50);
        var consulta = _db.Usuarios.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            buscar = buscar.Trim();
            consulta = consulta.Where(u => u.NombreCompleto.Contains(buscar)
                || u.Matricula.Contains(buscar)
                || u.CorreoInstitucional.Contains(buscar));
        }

        var total = await consulta.CountAsync();
        var lista = await consulta
            .OrderBy(u => u.NombreCompleto)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .Select(u => new { u.Id, u.NombreCompleto, u.Matricula, u.CorreoInstitucional, u.Rol, u.EstadoConductor, u.Suspendido, u.FechaRegistro })
            .ToListAsync();
        return Ok(new { total, pagina, tamanoPagina, usuarios = lista });
    }

    // POST api/admin/usuarios/5/suspender — Suspender una cuenta.
    [HttpPost("usuarios/{id:int}/suspender")]
    public async Task<IActionResult> Suspender(int id)
    {
        if (id == MiId) return BadRequest("No puedes suspender tu propia cuenta.");
        var u = await _db.Usuarios.FindAsync(id);
        if (u == null) return NotFound();
        u.Suspendido = true;
        await _db.SaveChangesAsync();
        return Ok(new { mensaje = "Cuenta suspendida." });
    }

    // POST api/admin/usuarios/5/reactivar
    [HttpPost("usuarios/{id:int}/reactivar")]
    public async Task<IActionResult> Reactivar(int id)
    {
        var u = await _db.Usuarios.FindAsync(id);
        if (u == null) return NotFound();
        u.Suspendido = false;
        await _db.SaveChangesAsync();
        return Ok(new { mensaje = "Cuenta reactivada." });
    }

    // GET api/admin/reportes?pagina=1&tamanoPagina=50&buscar=texto&estado=0
    // Lista paginada y filtrable para evitar respuestas ilimitadas.
    [HttpGet("reportes")]
    public async Task<IActionResult> Reportes(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 50,
        [FromQuery] string? buscar = null,
        [FromQuery] EstadoReporte? estado = null)
    {
        pagina = Math.Max(pagina, 1);
        tamanoPagina = Math.Clamp(tamanoPagina, 1, 50);
        var consulta = _db.Reportes.AsNoTracking();
        if (estado.HasValue) consulta = consulta.Where(r => r.Estado == estado.Value);
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            buscar = buscar.Trim();
            consulta = consulta.Where(r => r.Motivo.Contains(buscar)
                || r.Descripcion.Contains(buscar)
                || r.Reportante.NombreCompleto.Contains(buscar)
                || r.Reportado.NombreCompleto.Contains(buscar));
        }

        var total = await consulta.CountAsync();
        var lista = await consulta.Include(r => r.Reportante).Include(r => r.Reportado)
            .OrderByDescending(r => r.Fecha)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .Select(r => new { r.Id, Reportante = r.Reportante.NombreCompleto, Reportado = r.Reportado.NombreCompleto, r.ViajeId, r.Motivo, r.Descripcion, r.Estado, r.ResolucionAdmin, r.Fecha })
            .ToListAsync();
        return Ok(new { total, pagina, tamanoPagina, reportes = lista });
    }

    // POST api/admin/viajes/5/cancelar — Cancela un viaje abusivo o reportado.
    [HttpPost("viajes/{id:int}/cancelar")]
    public async Task<IActionResult> CancelarViaje(int id)
    {
        var viaje = await _db.Viajes.Include(v => v.Reservas)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (viaje == null) return NotFound("Viaje no encontrado.");
        if (viaje.Estado == EstadoViaje.Cancelado)
            return BadRequest("El viaje ya estaba cancelado.");

        viaje.Estado = EstadoViaje.Cancelado;
        var afectados = new List<int>();
        foreach (var reserva in viaje.Reservas.Where(r =>
            r.Estado == EstadoReserva.Activa || r.Estado == EstadoReserva.Solicitada))
        {
            reserva.Estado = EstadoReserva.Cancelada;
            afectados.Add(reserva.PasajeroId);
            _db.Notificaciones.Add(new Notificacion
            {
                UsuarioId = reserva.PasajeroId,
                ViajeId = viaje.Id,
                Titulo = "Viaje cancelado por administración",
                Mensaje = $"El viaje {viaje.Origen} → {viaje.Destino} fue cancelado por administración.",
                Tipo = TipoNotificacion.ViajeCancelado
            });
        }
        await _db.SaveChangesAsync();
        foreach (var pasajeroId in afectados.Distinct())
            await _hub.Clients.Group($"usuario-{pasajeroId}").SendAsync("NotificacionNueva", new
            {
                titulo = "Viaje cancelado por administración",
                mensaje = $"El viaje {viaje.Origen} → {viaje.Destino} fue cancelado por administración.",
                viajeId = viaje.Id
            });
        await _hub.Clients.Group($"viaje-{viaje.Id}").SendAsync("ViajeActualizado", new
        {
            id = viaje.Id,
            estado = EstadoViaje.Cancelado
        });
        return Ok(new { mensaje = "Viaje cancelado y pasajeros notificados." });
    }

    // POST api/admin/usuarios/5/revocar-conductor — Revoca permiso y
    // desactiva vehículos; también cancela viajes futuros del usuario.
    [HttpPost("usuarios/{id:int}/revocar-conductor")]
    public async Task<IActionResult> RevocarConductor(int id)
    {
        if (id == MiId) return BadRequest("No puedes revocar tu propio permiso.");
        var usuario = await _db.Usuarios.Include(u => u.Vehiculos)
            .FirstOrDefaultAsync(u => u.Id == id);
        if (usuario == null) return NotFound();

        usuario.EstadoConductor = EstadoConductor.Rechazado;
        usuario.Rol = RolUsuario.Pasajero;
        foreach (var vehiculo in usuario.Vehiculos) vehiculo.Activo = false;

        var viajes = await _db.Viajes.Include(v => v.Reservas)
            .Where(v => v.ConductorId == id
                && v.FechaHoraSalida > DateTime.UtcNow
                && v.Estado != EstadoViaje.Cancelado)
            .ToListAsync();
        var afectados = new List<int>();
        foreach (var viaje in viajes)
        {
            viaje.Estado = EstadoViaje.Cancelado;
            foreach (var reserva in viaje.Reservas.Where(r =>
                r.Estado == EstadoReserva.Activa || r.Estado == EstadoReserva.Solicitada))
            {
                reserva.Estado = EstadoReserva.Cancelada;
                afectados.Add(reserva.PasajeroId);
                _db.Notificaciones.Add(new Notificacion
                {
                    UsuarioId = reserva.PasajeroId,
                    ViajeId = viaje.Id,
                    Titulo = "Viaje cancelado",
                    Mensaje = "Un viaje futuro fue cancelado porque se revocó el permiso del conductor.",
                    Tipo = TipoNotificacion.ViajeCancelado
                });
            }
        }
        await _db.SaveChangesAsync();
        foreach (var pasajeroId in afectados.Distinct())
            await _hub.Clients.Group($"usuario-{pasajeroId}").SendAsync("NotificacionNueva", new
            {
                titulo = "Viaje cancelado",
                mensaje = "Un viaje futuro fue cancelado porque se revocó el permiso del conductor.",
                viajeId = (int?)null
            });
        return Ok(new { mensaje = "Permiso de conductor revocado y viajes futuros cancelados." });
    }

    // POST api/admin/reportes/5/resolver — Resolver un reporte.
    [HttpPost("reportes/{id:int}/resolver")]
    public async Task<IActionResult> ResolverReporte(int id, [FromBody] ResolverReporteDto dto)
    {
        var r = await _db.Reportes.FindAsync(id);
        if (r == null) return NotFound();
        r.Estado = dto.Resuelto ? EstadoReporte.Resuelto : EstadoReporte.Desestimado;
        r.ResolucionAdmin = dto.Resolucion;
        _db.Notificaciones.Add(new Notificacion
        {
            UsuarioId = r.ReportanteId, Titulo = "Tu reporte fue atendido",
            Mensaje = dto.Resolucion ?? "El administrador revisó tu reporte.",
            Tipo = TipoNotificacion.ReporteActualizado
        });
        await _db.SaveChangesAsync();
        return Ok(new { mensaje = "Reporte actualizado." });
    }

    public record ResolverReporteDto(bool Resuelto, string? Resolucion);
}
