using System.Security.Claims;
using CardiRaite.Api.Data;
using CardiRaite.Api.Dtos;
using CardiRaite.Api.Hubs;
using CardiRaite.Api.Models;
using CardiRaite.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CardiRaite.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ViajesController : ControllerBase
{
    private readonly CardiRaiteDbContext _db;
    private readonly IHubContext<CardiRaiteHub> _hub;
    public ViajesController(CardiRaiteDbContext db, IHubContext<CardiRaiteHub> hub)
    {
        _db = db;
        _hub = hub;
    }
    private int MiId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // Avisa en tiempo real a un usuario: se guarda la notificación en
    // la base (como siempre) y además se emite por SignalR a su grupo
    // personal "usuario-{id}" para que le llegue al instante.
    private async Task AvisarAsync(int usuarioId, string titulo, string mensaje, int? viajeId, TipoNotificacion tipo)
    {
        _db.Notificaciones.Add(new Notificacion
        {
            UsuarioId = usuarioId, ViajeId = viajeId,
            Titulo = titulo, Mensaje = mensaje, Tipo = tipo
        });
        await _hub.Clients.Group($"usuario-{usuarioId}").SendAsync("NotificacionNueva",
            new { titulo, mensaje, viajeId });
    }

    private static bool EsCampusValido(string? lugar)
    {
        if (string.IsNullOrWhiteSpace(lugar)) return false;
        return lugar.Contains("UTTT", StringComparison.OrdinalIgnoreCase)
            || lugar.Contains("Campus", StringComparison.OrdinalIgnoreCase)
            || lugar.Contains("Universidad", StringComparison.OrdinalIgnoreCase);
    }

    private ViajeDto ADto(Viaje v, double promedio) => new(
        v.Id, v.ConductorId, v.Conductor.NombreCompleto,
        $"{v.Vehiculo.Marca} {v.Vehiculo.Modelo} {v.Vehiculo.Anio} · {v.Vehiculo.Color} · {v.Vehiculo.Placas}",
        v.Origen, v.Destino, v.FechaHoraSalida, v.Aportacion,
        v.LugaresTotales, v.LugaresDisponibles, v.Tipo, v.DiasRecurrentes, v.Estado, promedio,
        v.Conductor.FotoPerfilUrl);

    // GET api/viajes/buscar?destino=Tula&fecha=2026-11-10
    // Filtros opcionales por destino, fecha y horario. Solo viajes
    // publicados, futuros y con lugares disponibles.
    // Filtros nuevos (todos opcionales): origen, horaDesde/horaHasta
    // (formato "07:00"), aportacionMax, minLugares, soloVerificados
    // (conductor aprobado) y ordenar ("hora" | "precio" | "valoracion").
    // Compatibilidad: si NO vienen pagina ni tamanoPagina en la query,
    // devuelve la LISTA directa como siempre. Si viene alguno de los dos,
    // devuelve { total, pagina, tamanoPagina, viajes }.
    [HttpGet("buscar")]
    public async Task<IActionResult> Buscar(
        [FromQuery] string? destino,
        [FromQuery] DateTime? fecha,
        [FromQuery] string? origen,
        [FromQuery] TimeSpan? horaDesde,
        [FromQuery] TimeSpan? horaHasta,
        [FromQuery] decimal? aportacionMax,
        [FromQuery] int? minLugares,
        [FromQuery] bool soloVerificados = false,
        [FromQuery] string? ordenar = "hora",
        [FromQuery] int? pagina = null,
        [FromQuery] int? tamanoPagina = null)
    {
        var paginado = pagina.HasValue || tamanoPagina.HasValue;
        var numPagina = Math.Max(pagina ?? 1, 1);
        var tamano = Math.Clamp(tamanoPagina ?? 20, 1, 50);

        var consulta = _db.Viajes
            .AsNoTracking()
            .Include(v => v.Conductor).Include(v => v.Vehiculo)
            .Where(v => v.Estado == EstadoViaje.Publicado
                        && v.FechaHoraSalida > DateTime.UtcNow
                        && v.LugaresDisponibles > 0);
        if (!string.IsNullOrWhiteSpace(destino))
            consulta = consulta.Where(v => v.Destino.Contains(destino) || v.Origen.Contains(destino));
        if (fecha.HasValue)
            consulta = consulta.Where(v => v.FechaHoraSalida.Date == fecha.Value.Date);
        if (!string.IsNullOrWhiteSpace(origen))
            consulta = consulta.Where(v => v.Origen.Contains(origen));
        if (aportacionMax.HasValue)
            consulta = consulta.Where(v => v.Aportacion <= aportacionMax.Value);
        if (minLugares.HasValue)
            consulta = consulta.Where(v => v.LugaresDisponibles >= minLugares.Value);
        if (horaDesde.HasValue)
        {
            var desde = horaDesde.Value;
            consulta = consulta.Where(v =>
                v.FechaHoraSalida.Hour > desde.Hours ||
                (v.FechaHoraSalida.Hour == desde.Hours && v.FechaHoraSalida.Minute >= desde.Minutes));
        }
        if (horaHasta.HasValue)
        {
            var hasta = horaHasta.Value;
            consulta = consulta.Where(v =>
                v.FechaHoraSalida.Hour < hasta.Hours ||
                (v.FechaHoraSalida.Hour == hasta.Hours && v.FechaHoraSalida.Minute <= hasta.Minutes));
        }
        if (soloVerificados)
            consulta = consulta.Where(v => v.Conductor.EstadoConductor == EstadoConductor.Aprobado);

        // Para los órdenes que SQL puede resolver directamente, paginar
        // antes de materializar evita cargar miles de viajes en memoria.
        // El orden por valoración conserva el camino existente porque
        // requiere agregar calificaciones antes de ordenar.
        var totalFiltrado = 0;
        var paginaAplicadaEnSql = false;
        if (paginado && !string.Equals(ordenar, "valoracion", StringComparison.OrdinalIgnoreCase))
        {
            totalFiltrado = await consulta.CountAsync();
            consulta = string.Equals(ordenar, "precio", StringComparison.OrdinalIgnoreCase)
                ? consulta.OrderBy(v => v.Aportacion).ThenBy(v => v.FechaHoraSalida)
                : consulta.OrderBy(v => v.FechaHoraSalida);
            consulta = consulta.Skip((numPagina - 1) * tamano).Take(tamano);
            paginaAplicadaEnSql = true;
        }

        // Incluso la llamada compatible sin parámetros queda limitada a 50
        // elementos. Para los órdenes resolubles por SQL también se limita
        // antes de materializar, evitando traer miles de filas a memoria.
        if (!paginado && !string.Equals(ordenar, "valoracion", StringComparison.OrdinalIgnoreCase))
        {
            consulta = string.Equals(ordenar, "precio", StringComparison.OrdinalIgnoreCase)
                ? consulta.OrderBy(v => v.Aportacion).ThenBy(v => v.FechaHoraSalida).Take(50)
                : consulta.OrderBy(v => v.FechaHoraSalida).Take(50);
        }
        else if (!paginado)
        {
            // También limita en SQL el orden por valoración; así una llamada
            // antigua sin parámetros no materializa todos los viajes.
            consulta = consulta
                .OrderByDescending(v => _db.Calificaciones
                    .Where(c => c.CalificadoId == v.ConductorId)
                    .Select(c => (double?)c.Puntuacion)
                    .Average() ?? 0)
                .ThenBy(v => v.FechaHoraSalida)
                .Take(50);
        }

        var viajes = await consulta.ToListAsync();

        // Promedio por conductor en memoria: una sola consulta para
        // todos los conductores de la lista (proyecto escolar,
        // no hace falta SQL perfecto aquí).
        var conductorIds = viajes.Select(v => v.ConductorId).Distinct().ToList();
        var promedios = await _db.Calificaciones
            .Where(c => conductorIds.Contains(c.CalificadoId))
            .GroupBy(c => c.CalificadoId)
            .Select(g => new { ConductorId = g.Key, Promedio = g.Average(c => c.Puntuacion) })
            .ToListAsync();
        var promPorConductor = promedios
            .ToDictionary(p => p.ConductorId, p => Math.Round(p.Promedio, 1));

        var conPromedio = viajes
            .Select(v => (Viaje: v, Promedio: promPorConductor.TryGetValue(v.ConductorId, out var p) ? p : 0))
            .ToList();

        // Ordenar: por defecto por hora de salida.
        conPromedio = (ordenar ?? "hora").ToLower() switch
        {
            "precio" => conPromedio
                .OrderBy(x => x.Viaje.Aportacion).ThenBy(x => x.Viaje.FechaHoraSalida).ToList(),
            "valoracion" => conPromedio
                .OrderByDescending(x => x.Promedio).ThenBy(x => x.Viaje.FechaHoraSalida).ToList(),
            _ => conPromedio.OrderBy(x => x.Viaje.FechaHoraSalida).ToList(),
        };

        var resultado = conPromedio.Select(x => ADto(x.Viaje, x.Promedio)).ToList();

        // Sin paginación: lista directa, como siempre.
        if (!paginado) return Ok(resultado.Take(50).ToList());

        var total = paginaAplicadaEnSql ? totalFiltrado : resultado.Count;
        var paginaItems = paginaAplicadaEnSql
            ? resultado
            : resultado.Skip((numPagina - 1) * tamano).Take(tamano).ToList();
        return Ok(new { total, pagina = numPagina, tamanoPagina = tamano, viajes = paginaItems });
    }

    // GET api/viajes/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> PorId(int id)
    {
        var v = await _db.Viajes.Include(x => x.Conductor).Include(x => x.Vehiculo)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (v == null) return NotFound();
        var prom = await _db.Calificaciones.Where(c => c.CalificadoId == v.ConductorId)
            .Select(c => (double?)c.Puntuacion).AverageAsync() ?? 0;
        return Ok(ADto(v, Math.Round(prom, 1)));
    }

    // GET api/viajes/5/detalle — Todo lo que necesita la pantalla
    // de detalle: viaje, conductor con verificaciones, vehículo,
    // últimas reseñas del conductor y mi reserva en ese viaje.
    // El teléfono del conductor SOLO se muestra si quien consulta
    // es el propio conductor o tiene una reserva Activa en el viaje.
    [HttpGet("{id:int}/detalle")]
    public async Task<IActionResult> Detalle(int id)
    {
        var v = await _db.Viajes.Include(x => x.Conductor).Include(x => x.Vehiculo)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (v == null) return NotFound();
        var conductor = v.Conductor;

        var promedio = await PerfilHelper.PromedioAsync(_db, conductor.Id);
        var totalResenas = await _db.Calificaciones.CountAsync(c => c.CalificadoId == conductor.Id);
        var totalViajes = await _db.Viajes.CountAsync(x => x.ConductorId == conductor.Id);
        var resenas = await PerfilHelper.ResenasRecientesAsync(_db, conductor.Id);

        // Mi reserva Solicitada o Activa en este viaje, si tengo una.
        var miReserva = await _db.Reservas
            .Where(r => r.ViajeId == id && r.PasajeroId == MiId
                && (r.Estado == EstadoReserva.Solicitada || r.Estado == EstadoReserva.Activa))
            .Select(r => new { r.Id, r.Estado, r.CantidadLugares })
            .FirstOrDefaultAsync();

        // Teléfono solo para el conductor o pasajeros con reserva Activa.
        var tengoReservaActiva = await _db.Reservas.AnyAsync(r => r.ViajeId == id
            && r.PasajeroId == MiId && r.Estado == EstadoReserva.Activa);
        string? telefono = (MiId == conductor.Id || tengoReservaActiva) ? conductor.Telefono : null;

        return Ok(new
        {
            viaje = new
            {
                v.Id, v.Origen, v.Destino, v.FechaHoraSalida, v.Aportacion,
                v.LugaresTotales, v.LugaresDisponibles, v.Tipo, v.Estado
            },
            conductor = new
            {
                id = conductor.Id,
                nombre = conductor.NombreCompleto,
                matricula = conductor.Matricula,
                carrera = conductor.Carrera,
                fotoPerfilUrl = conductor.FotoPerfilUrl,
                promedio,
                totalResenas,
                totalViajesComoConductor = totalViajes,
                verificaciones = PerfilHelper.Verificaciones(conductor),
                telefono
            },
            vehiculo = new
            {
                v.Vehiculo.Marca, v.Vehiculo.Modelo, v.Vehiculo.Anio,
                v.Vehiculo.Color, v.Vehiculo.Placas
            },
            resenas,
            miReserva
        });
    }

    // GET api/viajes/mis-viajes — Viajes que yo publiqué como conductor.
    [HttpGet("mis-viajes")]
    [Authorize(Policy = "UsuarioNoAdministrador")]
    public async Task<IActionResult> MisViajes()
    {
        var viajes = await _db.Viajes.Include(v => v.Conductor).Include(v => v.Vehiculo)
            .Where(v => v.ConductorId == MiId).OrderByDescending(v => v.FechaHoraSalida).ToListAsync();
        return Ok(viajes.Select(v => ADto(v, 0)));
    }

    // POST api/viajes — Solo conductores aprobados.
    [HttpPost]
    [Authorize(Policy = "UsuarioNoAdministrador")]
    public async Task<IActionResult> Crear(CrearViajeDto dto)
    {
        var conductor = await _db.Usuarios.FindAsync(MiId);
        if (conductor == null) return NotFound();
        if (conductor.EstadoConductor != EstadoConductor.Aprobado)
            return BadRequest("Primero debes ser aprobado como conductor por un administrador.");
        if (conductor.Suspendido) return BadRequest("Tu cuenta está suspendida.");

        var vehiculo = await _db.Vehiculos.FirstOrDefaultAsync(v => v.Id == dto.VehiculoId && v.UsuarioId == MiId);
        if (vehiculo == null) return BadRequest("Ese vehículo no es tuyo.");
        if (!vehiculo.Activo) return BadRequest("Ese vehículo está inactivo.");
        if (dto.LugaresTotales > vehiculo.AsientosPasajeros)
            return BadRequest($"El vehículo solo tiene {vehiculo.AsientosPasajeros} asientos para pasajeros.");
        if (dto.FechaHoraSalida <= DateTime.UtcNow)
            return BadRequest("La fecha de salida debe ser en el futuro.");

        var origen = dto.Origen.Trim();
        var destino = dto.Destino.Trim();

        // Regla del PDF: uno de los extremos es siempre el campus UTTT.
        if (!EsCampusValido(origen) && !EsCampusValido(destino))
            return BadRequest("Uno de los extremos del viaje debe ser el campus UTTT.");

        var viaje = new Viaje
        {
            ConductorId = MiId, VehiculoId = vehiculo.Id, Origen = origen, Destino = destino,
            FechaHoraSalida = dto.FechaHoraSalida, Aportacion = dto.Aportacion,
            LugaresTotales = dto.LugaresTotales, LugaresDisponibles = dto.LugaresTotales,
            Tipo = dto.Tipo, DiasRecurrentes = string.IsNullOrWhiteSpace(dto.DiasRecurrentes) ? null : dto.DiasRecurrentes.Trim(),
            FechaFinRecurrencia = dto.FechaFinRecurrencia
        };
        _db.Viajes.Add(viaje);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(PorId), new { id = viaje.Id }, new { viaje.Id, mensaje = "Viaje publicado." });
    }

    // PUT api/viajes/5 — El conductor edita su propio viaje.
    // Solo si el viaje sigue Activo (Publicado o Completo). No se puede
    // bajar el cupo por debajo de los lugares ya ocupados (reservas
    // Solicitada + Activa). Si hay pasajeros confirmados y cambió la
    // fecha, el origen, el destino o la aportación, se les avisa con
    // una notificación y en tiempo real (ViajeActualizado).
    [HttpPut("{id:int}")]
    [Authorize(Policy = "UsuarioNoAdministrador")]
    public async Task<IActionResult> Editar(int id, EditarViajeDto dto)
    {
        var viaje = await _db.Viajes.Include(v => v.Reservas).Include(v => v.Conductor).Include(v => v.Vehiculo)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (viaje == null) return NotFound("Viaje no encontrado.");
        if (viaje.ConductorId != MiId) return Forbid();
        if (viaje.Estado == EstadoViaje.Cancelado)
            return Conflict("Este viaje ya fue cancelado y no se puede editar.");
        if (dto.FechaHoraSalida <= DateTime.UtcNow)
            return BadRequest("La fecha de salida debe ser en el futuro.");

        var ocupados = viaje.Reservas
            .Where(r => r.Estado == EstadoReserva.Solicitada || r.Estado == EstadoReserva.Activa)
            .Sum(r => r.CantidadLugares);
        if (dto.LugaresTotales < ocupados)
            return Conflict($"No puedes bajar el cupo a {dto.LugaresTotales} lugares: ya hay {ocupados} lugar(es) ocupado(s).");
        if (dto.LugaresTotales > viaje.Vehiculo.AsientosPasajeros)
            return BadRequest($"El vehículo solo tiene {viaje.Vehiculo.AsientosPasajeros} asientos para pasajeros.");

        var origen = dto.Origen.Trim();
        var destino = dto.Destino.Trim();

        // Uno de los extremos siempre es el campus UTTT.
        if (!EsCampusValido(origen) && !EsCampusValido(destino))
            return BadRequest("Uno de los extremos del viaje debe ser el campus UTTT.");

        var cambioFecha = dto.FechaHoraSalida != viaje.FechaHoraSalida;
        var cambioRuta = origen != viaje.Origen || destino != viaje.Destino;
        var cambioAportacion = dto.Aportacion != viaje.Aportacion;
        var hayCambioImportante = cambioFecha || cambioRuta || cambioAportacion;

        viaje.Origen = origen;
        viaje.Destino = destino;
        viaje.FechaHoraSalida = dto.FechaHoraSalida;
        viaje.Aportacion = dto.Aportacion;
        viaje.LugaresTotales = dto.LugaresTotales;
        // Los lugares disponibles se recalculan con el cupo nuevo.
        viaje.LugaresDisponibles = dto.LugaresTotales - ocupados;
        viaje.Estado = viaje.LugaresDisponibles == 0 ? EstadoViaje.Completo : EstadoViaje.Publicado;

        var avisados = 0;
        if (hayCambioImportante)
        {
            var confirmados = viaje.Reservas
                .Where(r => r.Estado == EstadoReserva.Activa)
                .Select(r => r.PasajeroId).Distinct().ToList();
            foreach (var pasajeroId in confirmados)
            {
                await AvisarAsync(pasajeroId, "Tu viaje cambió",
                    $"Tu viaje a {viaje.Destino} cambió: nueva salida {viaje.FechaHoraSalida:dd/MM/yyyy HH:mm}. Revisa los detalles.",
                    viaje.Id, TipoNotificacion.General);
                avisados++;
            }
        }

        await _db.SaveChangesAsync();

        var promedio = await PerfilHelper.PromedioAsync(_db, viaje.ConductorId);
        var dtoActualizado = ADto(viaje, promedio);
        await _hub.Clients.Group($"viaje-{viaje.Id}").SendAsync("ViajeActualizado", dtoActualizado);
        return Ok(new { viaje = dtoActualizado, pasajerosAvisados = avisados });
    }

    // GET api/viajes/5/pasajeros — Quiénes van en este viaje.
    // Solo el conductor dueño del viaje (o un admin). Devuelve nombre,
    // matrícula, carrera, correo y teléfono de cada pasajero: estos
    // datos NUNCA salen en endpoints públicos, solo aquí, para que el
    // conductor sepa con quién viaja.
    [HttpGet("{id:int}/pasajeros")]
    public async Task<IActionResult> Pasajeros(int id)
    {
        var viaje = await _db.Viajes.FindAsync(id);
        if (viaje == null) return NotFound("Viaje no encontrado.");
        if (viaje.ConductorId != MiId && !User.IsInRole("Administrador")) return Forbid();

        var lista = await _db.Reservas.Include(r => r.Pasajero)
            .Where(r => r.ViajeId == id)
            .OrderBy(r => r.FechaReserva)
            .Select(r => new
            {
                ReservaId = r.Id,
                PasajeroId = r.PasajeroId,
                NombreCompleto = r.Pasajero.NombreCompleto,
                Matricula = r.Pasajero.Matricula,
                Carrera = r.Pasajero.Carrera,
                FotoPerfilUrl = r.Pasajero.FotoPerfilUrl,
                CorreoInstitucional = r.Pasajero.CorreoInstitucional,
                Telefono = r.Pasajero.Telefono,
                CantidadLugares = r.CantidadLugares,
                EstadoReserva = r.Estado,
                FechaReserva = r.FechaReserva
            })
            .ToListAsync();
        return Ok(lista);
    }

    // POST api/viajes/5/regreso — Crea el viaje de vuelta con origen
    // y destino invertidos. Solo el conductor del viaje original.
    [HttpPost("{id:int}/regreso")]
    [Authorize(Policy = "UsuarioNoAdministrador")]
    public async Task<IActionResult> CrearRegreso(int id, CrearViajeRegresoDto dto)
    {
        var original = await _db.Viajes.FindAsync(id);
        if (original == null) return NotFound("Viaje no encontrado.");
        if (original.ConductorId != MiId) return Forbid();
        if (dto.FechaHoraSalida <= DateTime.UtcNow)
            return BadRequest("La fecha de salida del viaje de regreso debe ser en el futuro.");

        var regreso = new Viaje
        {
            ConductorId = original.ConductorId,
            VehiculoId = original.VehiculoId,
            Origen = original.Destino,
            Destino = original.Origen,
            FechaHoraSalida = dto.FechaHoraSalida,
            Aportacion = original.Aportacion,
            LugaresTotales = original.LugaresTotales,
            // El regreso es un viaje nuevo: nace con todos sus lugares libres,
            // aunque el original ya estuviera completo (0 disponibles).
            LugaresDisponibles = original.LugaresTotales,
            Tipo = TipoViaje.Unico,
            Estado = EstadoViaje.Publicado
        };
        _db.Viajes.Add(regreso);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(PorId), new { id = regreso.Id }, new { regreso.Id, mensaje = "Viaje de regreso creado." });
    }

    // DELETE api/viajes/5 — El conductor cancela su viaje y se avisa a los pasajeros.
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "UsuarioNoAdministrador")]
    public async Task<IActionResult> Cancelar(int id)
    {
        var viaje = await _db.Viajes.Include(v => v.Reservas).FirstOrDefaultAsync(v => v.Id == id);
        if (viaje == null) return NotFound();
        if (viaje.ConductorId != MiId) return Forbid();
        if (viaje.Estado == EstadoViaje.Cancelado) return BadRequest("El viaje ya estaba cancelado.");

        viaje.Estado = EstadoViaje.Cancelado;
        // Se cancelan las reservas Activa y las Solicitada (pendientes de aceptar).
        var afectados = new List<int>();
        foreach (var r in viaje.Reservas.Where(r => r.Estado == EstadoReserva.Activa
            || r.Estado == EstadoReserva.Solicitada))
        {
            r.Estado = EstadoReserva.Cancelada;
            afectados.Add(r.PasajeroId);
            _db.Notificaciones.Add(new Notificacion
            {
                UsuarioId = r.PasajeroId, ViajeId = viaje.Id,
                Titulo = "Viaje cancelado",
                Mensaje = $"El viaje {viaje.Origen} → {viaje.Destino} fue cancelado por el conductor.",
                Tipo = TipoNotificacion.ViajeCancelado
            });
        }
        await _db.SaveChangesAsync();
        // Tiempo real: avisar a cada pasajero afectado y al grupo del viaje.
        foreach (var pasajeroId in afectados.Distinct())
        {
            await _hub.Clients.Group($"usuario-{pasajeroId}").SendAsync("NotificacionNueva",
                new
                {
                    titulo = "Viaje cancelado",
                    mensaje = $"El viaje {viaje.Origen} → {viaje.Destino} fue cancelado por el conductor.",
                    viajeId = viaje.Id
                });
        }
        await _hub.Clients.Group($"viaje-{viaje.Id}").SendAsync("ViajeActualizado",
            new { id = viaje.Id, estado = EstadoViaje.Cancelado });
        return Ok(new { mensaje = "Viaje cancelado y pasajeros avisados." });
    }
}
