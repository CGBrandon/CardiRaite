using CardiRaite.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CardiRaite.Api.Data;

// Contexto de EF Core: aquí se define cómo cada modelo
// se convierte en tabla en SQL Server y cómo se relacionan.
public class CardiRaiteDbContext : DbContext
{
    public CardiRaiteDbContext(DbContextOptions<CardiRaiteDbContext> options)
        : base(options)
    {
    }

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Vehiculo> Vehiculos => Set<Vehiculo>();
    public DbSet<Viaje> Viajes => Set<Viaje>();
    public DbSet<Reserva> Reservas => Set<Reserva>();
    public DbSet<Calificacion> Calificaciones => Set<Calificacion>();
    public DbSet<Reporte> Reportes => Set<Reporte>();
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<Mensaje> Mensajes => Set<Mensaje>();
    public DbSet<RutaFavorita> RutasFavoritas => Set<RutaFavorita>();
    public DbSet<VerificacionCorreo> VerificacionesCorreo => Set<VerificacionCorreo>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Un correo y una matrícula no se pueden repetir.
        modelBuilder.Entity<Usuario>().HasIndex(u => u.CorreoInstitucional).IsUnique();
        modelBuilder.Entity<Usuario>().HasIndex(u => u.Matricula).IsUnique();

        // Las placas no se pueden repetir.
        modelBuilder.Entity<Vehiculo>().HasIndex(v => v.Placas).IsUnique();

        // Aportación con 2 decimales.
        modelBuilder.Entity<Viaje>().Property(v => v.Aportacion).HasColumnType("decimal(10,2)");

        // RowVersion: SQL Server lo actualiza solo en cada cambio.
        // Sirve para la concurrencia optimista en las reservas.
        modelBuilder.Entity<Viaje>().Property(v => v.RowVersion).IsRowVersion();

        // Vehículo pertenece a un usuario; si se borra el usuario,
        // se borran sus vehículos (no debería pasar en producción,
        // se prefiere suspender la cuenta).
        modelBuilder.Entity<Vehiculo>()
            .HasOne(v => v.Usuario)
            .WithMany(u => u.Vehiculos)
            .HasForeignKey(v => v.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);

        // Viaje: conductor y vehículo. No se borra en cascada el
        // conductor al borrar un viaje, por eso Restrict.
        modelBuilder.Entity<Viaje>()
            .HasOne(v => v.Conductor)
            .WithMany(u => u.ViajesComoConductor)
            .HasForeignKey(v => v.ConductorId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Viaje>()
            .HasOne(v => v.Vehiculo)
            .WithMany(vh => vh.Viajes)
            .HasForeignKey(v => v.VehiculoId)
            .OnDelete(DeleteBehavior.Restrict);

        // Reserva: viaje y pasajero.
        modelBuilder.Entity<Reserva>()
            .HasOne(r => r.Viaje)
            .WithMany(v => v.Reservas)
            .HasForeignKey(r => r.ViajeId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Reserva>()
            .HasOne(r => r.Pasajero)
            .WithMany(u => u.Reservas)
            .HasForeignKey(r => r.PasajeroId)
            .OnDelete(DeleteBehavior.Restrict);

        // Calificación: quien califica y quien es calificado.
        modelBuilder.Entity<Calificacion>()
            .HasOne(c => c.Calificador)
            .WithMany()
            .HasForeignKey(c => c.CalificadorId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Calificacion>()
            .HasOne(c => c.Calificado)
            .WithMany()
            .HasForeignKey(c => c.CalificadoId)
            .OnDelete(DeleteBehavior.Restrict);

        // Reporte: quien reporta y quien es reportado.
        modelBuilder.Entity<Reporte>()
            .HasOne(r => r.Reportante)
            .WithMany()
            .HasForeignKey(r => r.ReportanteId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Reporte>()
            .HasOne(r => r.Reportado)
            .WithMany()
            .HasForeignKey(r => r.ReportadoId)
            .OnDelete(DeleteBehavior.Restrict);

        // Notificación pertenece a un usuario.
        modelBuilder.Entity<Notificacion>()
            .HasOne(n => n.Usuario)
            .WithMany(u => u.Notificaciones)
            .HasForeignKey(n => n.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);

        // Mensaje: pertenece a un viaje y lo escribe un usuario.
        // No se borra en cascada desde Viajes: junto con la relación
        // opcional a Reserva produciría múltiples rutas de cascada en SQL
        // Server/Azure SQL. Los viajes se cancelan lógicamente.
        modelBuilder.Entity<Mensaje>()
            .HasOne(m => m.Viaje)
            .WithMany()
            .HasForeignKey(m => m.ViajeId)
            .OnDelete(DeleteBehavior.NoAction);

        modelBuilder.Entity<Mensaje>()
            .HasOne(m => m.Remitente)
            .WithMany()
            .HasForeignKey(m => m.RemitenteId)
            .OnDelete(DeleteBehavior.Restrict);

        // La reserva del mensaje es opcional; si se borra la reserva,
        // el mensaje queda como mensaje del viaje (ReservaId en null).
        modelBuilder.Entity<Mensaje>()
            .HasOne(m => m.Reserva)
            .WithMany()
            .HasForeignKey(m => m.ReservaId)
            .OnDelete(DeleteBehavior.SetNull);

        // Ruta favorita: pertenece a un usuario. No se puede repetir
        // la misma combinación de origen y destino para un usuario.
        modelBuilder.Entity<RutaFavorita>()
            .HasOne(r => r.Usuario)
            .WithMany()
            .HasForeignKey(r => r.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<RutaFavorita>()
            .HasIndex(r => new { r.UsuarioId, r.Origen, r.Destino })
            .IsUnique();

        // Verificación de correo (Fase 1): pertenece a un usuario;
        // si se borra el usuario, se borran sus códigos. El índice
        // en UsuarioId acelera buscar "el código vigente de este
        // alumno", que es la consulta más común.
        modelBuilder.Entity<VerificacionCorreo>()
            .HasOne(v => v.Usuario)
            .WithMany(u => u.VerificacionesCorreo)
            .HasForeignKey(v => v.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<VerificacionCorreo>()
            .HasIndex(v => v.UsuarioId);
    }

    // Datos de demostración. Se ejecuta al arrancar la app
    // (Program.cs) solo si la base está vacía.
    // ATENCIÓN: las contraseñas de abajo son SOLO PARA DEMO en local.
    // Cámbialas antes de mostrar el proyecto fuera de tu equipo
    // y nunca subas contraseñas reales a GitHub.
    public static void Seed(CardiRaiteDbContext db)
    {
        if (db.Usuarios.Any()) return; // Ya hay datos, no sembrar dos veces.

        var hasher = new PasswordHasher<Usuario>();

        var admin = new Usuario
        {
            NombreCompleto = "Administrador UTTT",
            Matricula = "ADMIN001",
            CorreoInstitucional = "admin@uttt.edu.mx",
            Telefono = "7730000000",
            Rol = RolUsuario.Administrador,
            // Cuentas demo: ya verificadas, para que el login de demo
            // siga funcionando igual que antes (Fase 1). La migración
            // V4VerificacionCorreo hace lo mismo con los usuarios que
            // ya existen en una base real.
            CorreoVerificado = true,
            FechaVerificacionCorreo = DateTime.UtcNow,
            FechaRegistro = DateTime.UtcNow
        };
        admin.PasswordHash = hasher.HashPassword(admin, "Admin123*");

        var ana = new Usuario
        {
            NombreCompleto = "Ana López García",
            Matricula = "22301001",
            CorreoInstitucional = "ana.lopez@uttt.edu.mx",
            Telefono = "7731111111",
            Carrera = "Ing. en Tecnologías de la Información",
            ContactoEmergencia = "Mamá de Ana - 7731111112",
            Rol = RolUsuario.Conductor,
            LicenciaVigente = "LIC-UTTT-001",
            NumeroPaseEstacionamiento = "PASE-2026-001",
            EstadoConductor = EstadoConductor.Aprobado,
            CorreoVerificado = true,
            FechaVerificacionCorreo = DateTime.UtcNow,
            FechaRegistro = DateTime.UtcNow
        };
        ana.PasswordHash = hasher.HashPassword(ana, "Ana123*");

        var carlos = new Usuario
        {
            NombreCompleto = "Carlos Pérez Hernández",
            Matricula = "22301002",
            CorreoInstitucional = "carlos.perez@uttt.edu.mx",
            Telefono = "7732222222",
            Carrera = "Ing. en Tecnologías de la Información",
            Rol = RolUsuario.Pasajero,
            CorreoVerificado = true,
            FechaVerificacionCorreo = DateTime.UtcNow,
            FechaRegistro = DateTime.UtcNow
        };
        carlos.PasswordHash = hasher.HashPassword(carlos, "Carlos123*");

        db.Usuarios.AddRange(admin, ana, carlos);
        db.SaveChanges();

        var vehiculo = new Vehiculo
        {
            UsuarioId = ana.Id,
            Marca = "Nissan",
            Modelo = "Versa",
            Anio = 2020,
            Color = "Blanco",
            Placas = "ABC123A",
            TarjetaCirculacion = "TC-2026-001",
            AsientosPasajeros = 4
        };
        db.Vehiculos.Add(vehiculo);
        db.SaveChanges();

        // Dos viajes futuros: uno sale del campus y otro llega al campus.
        // Uno de los extremos es siempre el campus UTTT (regla del PDF).
        var manana = DateTime.UtcNow.Date.AddDays(1);
        db.Viajes.AddRange(
            new Viaje
            {
                ConductorId = ana.Id,
                VehiculoId = vehiculo.Id,
                Origen = "Campus UTTT",
                Destino = "Tula de Allende",
                FechaHoraSalida = manana.AddHours(14), // Mañana 14:00 UTC aprox.
                Aportacion = 25,
                LugaresTotales = 4,
                LugaresDisponibles = 4,
                Tipo = TipoViaje.Recurrente,
                DiasRecurrentes = "Lunes,Martes,Miercoles,Jueves,Viernes",
                Estado = EstadoViaje.Publicado
            },
            new Viaje
            {
                ConductorId = ana.Id,
                VehiculoId = vehiculo.Id,
                Origen = "Tepeji del Río",
                Destino = "Campus UTTT",
                FechaHoraSalida = manana.AddDays(1).AddHours(7),
                Aportacion = 20,
                LugaresTotales = 4,
                LugaresDisponibles = 3, // Un lugar ya ocupado en la demo
                Tipo = TipoViaje.Unico,
                Estado = EstadoViaje.Publicado
            });
        db.SaveChanges();

        // Reserva demo de Carlos en el segundo viaje.
        var viaje2 = db.Viajes.OrderBy(v => v.Id).Skip(1).First();
        db.Reservas.Add(new Reserva
        {
            ViajeId = viaje2.Id,
            PasajeroId = carlos.Id,
            CantidadLugares = 1,
            Estado = EstadoReserva.Activa
        });
        db.SaveChanges();
    }
}
