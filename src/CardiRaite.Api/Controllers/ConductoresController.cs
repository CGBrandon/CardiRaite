using System.Security.Claims;
using CardiRaite.Api.Data;
using CardiRaite.Api.Dtos;
using CardiRaite.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardiRaite.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ConductoresController : ControllerBase
{
    private readonly CardiRaiteDbContext _db;
    public ConductoresController(CardiRaiteDbContext db) => _db = db;
    private int MiId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // POST api/conductores/registrar-vehiculo
    // El pasajero registra licencia, pase y vehículo. Queda Pendiente
    // hasta que el admin lo apruebe; si ya estaba aprobado, mantiene su estado.
    [HttpPost("registrar-vehiculo")]
    [Authorize(Policy = "UsuarioNoAdministrador")]
    public async Task<IActionResult> RegistrarVehiculo(RegistrarVehiculoDto dto)
    {
        var usuario = await _db.Usuarios.FindAsync(MiId);
        if (usuario == null) return NotFound();

        var placasNormalizadas = (dto.Placas ?? "").Replace("-", "").Replace(" ", "").Trim().ToUpperInvariant();
        if (await _db.Vehiculos.AnyAsync(v => v.Placas == placasNormalizadas))
            return BadRequest("Esas placas ya están registradas.");

        usuario.LicenciaVigente = dto.LicenciaVigente?.Trim() ?? usuario.LicenciaVigente;
        usuario.NumeroPaseEstacionamiento = dto.NumeroPaseEstacionamiento?.Trim() ?? usuario.NumeroPaseEstacionamiento;

        bool eraAprobado = usuario.EstadoConductor == EstadoConductor.Aprobado;
        if (!eraAprobado)
        {
            usuario.EstadoConductor = EstadoConductor.Pendiente;
        }

        _db.Vehiculos.Add(new Vehiculo
        {
            UsuarioId = MiId,
            Marca = dto.Marca.Trim(),
            Modelo = dto.Modelo.Trim(),
            Anio = dto.Anio,
            Color = dto.Color.Trim(),
            Placas = placasNormalizadas,
            TarjetaCirculacion = dto.TarjetaCirculacion.Trim(),
            AsientosPasajeros = dto.AsientosPasajeros
        });
        await _db.SaveChangesAsync();

        var mensaje = eraAprobado
            ? "Vehículo registrado exitosamente. Ya puedes seleccionarlo al publicar viajes."
            : "Solicitud enviada. Un administrador validará tu licencia y pase de estacionamiento.";

        return Ok(new { mensaje });
    }

    // GET api/conductores/mis-vehiculos
    [HttpGet("mis-vehiculos")]
    [Authorize(Policy = "UsuarioNoAdministrador")]
    public async Task<IActionResult> MisVehiculos()
    {
        var lista = await _db.Vehiculos.Where(v => v.UsuarioId == MiId)
            .Select(v => new { v.Id, v.Marca, v.Modelo, v.Anio, v.Color, v.Placas, v.AsientosPasajeros, v.Activo })
            .ToListAsync();
        return Ok(lista);
    }

    // GET api/conductores/pendientes — Solo admin.
    [HttpGet("pendientes")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Pendientes()
    {
        var lista = await _db.Usuarios
            .Where(u => u.EstadoConductor == EstadoConductor.Pendiente)
            .Include(u => u.Vehiculos)
            .Select(u => new ConductorPendienteDto(u.Id, u.NombreCompleto, u.Matricula,
                u.CorreoInstitucional, u.LicenciaVigente, u.NumeroPaseEstacionamiento,
                u.Vehiculos.Select(v => $"{v.Marca} {v.Modelo} {v.Anio} · {v.Color}").FirstOrDefault() ?? "",
                u.Vehiculos.Select(v => v.Placas).FirstOrDefault() ?? "", u.EstadoConductor, u.Carrera))
            .ToListAsync();
        return Ok(lista);
    }

    // POST api/conductores/5/aprobar — Solo admin.
    [HttpPost("{id:int}/aprobar")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Aprobar(int id) => await CambiarEstado(id, EstadoConductor.Aprobado, RolUsuario.Conductor, "Conductor aprobado.");

    // POST api/conductores/5/rechazar — Solo admin.
    [HttpPost("{id:int}/rechazar")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Rechazar(int id) => await CambiarEstado(id, EstadoConductor.Rechazado, RolUsuario.Pasajero, "Solicitud rechazada.");

    private async Task<IActionResult> CambiarEstado(int id, EstadoConductor estado, RolUsuario rol, string mensaje)
    {
        var usuario = await _db.Usuarios.FindAsync(id);
        if (usuario == null) return NotFound();
        usuario.EstadoConductor = estado;
        usuario.Rol = rol;
        _db.Notificaciones.Add(new Notificacion
        {
            UsuarioId = id, Titulo = "Tu solicitud de conductor",
            Mensaje = mensaje, Tipo = estado == EstadoConductor.Aprobado
                ? TipoNotificacion.ConductorAprobado : TipoNotificacion.ConductorRechazado
        });
        await _db.SaveChangesAsync();
        return Ok(new { mensaje });
    }
}
