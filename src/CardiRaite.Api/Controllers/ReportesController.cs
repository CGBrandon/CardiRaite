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
[Authorize(Policy = "UsuarioNoAdministrador")]
public class ReportesController : ControllerBase
{
    private readonly CardiRaiteDbContext _db;
    public ReportesController(CardiRaiteDbContext db) => _db = db;
    private int MiId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // POST api/reportes — Reportar una conducta indebida.
    [HttpPost]
    public async Task<IActionResult> Crear(CrearReporteDto dto)
    {
        if (dto.ReportadoId == MiId) return BadRequest("No puedes reportarte a ti mismo.");
        if (!await _db.Usuarios.AnyAsync(u => u.Id == dto.ReportadoId))
            return NotFound("Usuario reportado no encontrado.");
        if (dto.ViajeId.HasValue && !await _db.Viajes.AnyAsync(v => v.Id == dto.ViajeId.Value))
            return NotFound("Viaje no encontrado.");

        var reporte = new Reporte
        {
            ReportanteId = MiId, ReportadoId = dto.ReportadoId, ViajeId = dto.ViajeId,
            Motivo = dto.Motivo, Descripcion = dto.Descripcion
        };
        _db.Reportes.Add(reporte);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(MisReportes), new { }, new { reporte.Id, mensaje = "Reporte enviado. Un administrador lo revisará." });
    }

    // GET api/reportes/mis-reportes
    [HttpGet("mis-reportes")]
    public async Task<IActionResult> MisReportes()
    {
        var lista = await _db.Reportes.Include(r => r.Reportado)
            .Where(r => r.ReportanteId == MiId)
            .OrderByDescending(r => r.Fecha)
            .Take(100)
            .Select(r => new { r.Id, Reportado = r.Reportado.NombreCompleto, r.Motivo, r.Descripcion, r.Estado, r.ResolucionAdmin, r.Fecha })
            .ToListAsync();
        return Ok(lista);
    }
}
