IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE TABLE [Usuarios] (
        [Id] int NOT NULL IDENTITY,
        [NombreCompleto] nvarchar(150) NOT NULL,
        [Matricula] nvarchar(20) NOT NULL,
        [CorreoInstitucional] nvarchar(150) NOT NULL,
        [Telefono] nvarchar(20) NOT NULL,
        [FotoPerfilUrl] nvarchar(500) NULL,
        [ContactoEmergencia] nvarchar(150) NULL,
        [PasswordHash] nvarchar(max) NOT NULL,
        [Rol] int NOT NULL,
        [LicenciaVigente] nvarchar(50) NULL,
        [NumeroPaseEstacionamiento] nvarchar(50) NULL,
        [EstadoConductor] int NOT NULL,
        [Suspendido] bit NOT NULL,
        [FechaRegistro] datetime2 NOT NULL,
        CONSTRAINT [PK_Usuarios] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE TABLE [Vehiculos] (
        [Id] int NOT NULL IDENTITY,
        [UsuarioId] int NOT NULL,
        [Marca] nvarchar(50) NOT NULL,
        [Modelo] nvarchar(50) NOT NULL,
        [Anio] int NOT NULL,
        [Color] nvarchar(30) NOT NULL,
        [Placas] nvarchar(15) NOT NULL,
        [TarjetaCirculacion] nvarchar(50) NOT NULL,
        [AsientosPasajeros] int NOT NULL,
        [Activo] bit NOT NULL,
        CONSTRAINT [PK_Vehiculos] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Vehiculos_Usuarios_UsuarioId] FOREIGN KEY ([UsuarioId]) REFERENCES [Usuarios] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE TABLE [Viajes] (
        [Id] int NOT NULL IDENTITY,
        [ConductorId] int NOT NULL,
        [VehiculoId] int NOT NULL,
        [Origen] nvarchar(150) NOT NULL,
        [Destino] nvarchar(150) NOT NULL,
        [FechaHoraSalida] datetime2 NOT NULL,
        [Aportacion] decimal(10,2) NOT NULL,
        [LugaresTotales] int NOT NULL,
        [LugaresDisponibles] int NOT NULL,
        [Tipo] int NOT NULL,
        [DiasRecurrentes] nvarchar(200) NULL,
        [FechaFinRecurrencia] datetime2 NULL,
        [Estado] int NOT NULL,
        [FechaCreacion] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Viajes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Viajes_Usuarios_ConductorId] FOREIGN KEY ([ConductorId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Viajes_Vehiculos_VehiculoId] FOREIGN KEY ([VehiculoId]) REFERENCES [Vehiculos] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE TABLE [Calificaciones] (
        [Id] int NOT NULL IDENTITY,
        [ViajeId] int NOT NULL,
        [CalificadorId] int NOT NULL,
        [CalificadoId] int NOT NULL,
        [Puntuacion] int NOT NULL,
        [Comentario] nvarchar(500) NULL,
        [Fecha] datetime2 NOT NULL,
        CONSTRAINT [PK_Calificaciones] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Calificaciones_Usuarios_CalificadoId] FOREIGN KEY ([CalificadoId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Calificaciones_Usuarios_CalificadorId] FOREIGN KEY ([CalificadorId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Calificaciones_Viajes_ViajeId] FOREIGN KEY ([ViajeId]) REFERENCES [Viajes] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE TABLE [Notificaciones] (
        [Id] int NOT NULL IDENTITY,
        [UsuarioId] int NOT NULL,
        [Titulo] nvarchar(150) NOT NULL,
        [Mensaje] nvarchar(500) NOT NULL,
        [Tipo] int NOT NULL,
        [ViajeId] int NULL,
        [Leida] bit NOT NULL,
        [Fecha] datetime2 NOT NULL,
        CONSTRAINT [PK_Notificaciones] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Notificaciones_Usuarios_UsuarioId] FOREIGN KEY ([UsuarioId]) REFERENCES [Usuarios] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Notificaciones_Viajes_ViajeId] FOREIGN KEY ([ViajeId]) REFERENCES [Viajes] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE TABLE [Reportes] (
        [Id] int NOT NULL IDENTITY,
        [ReportanteId] int NOT NULL,
        [ReportadoId] int NOT NULL,
        [ViajeId] int NULL,
        [Motivo] nvarchar(100) NOT NULL,
        [Descripcion] nvarchar(1000) NOT NULL,
        [Estado] int NOT NULL,
        [ResolucionAdmin] nvarchar(500) NULL,
        [Fecha] datetime2 NOT NULL,
        CONSTRAINT [PK_Reportes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Reportes_Usuarios_ReportadoId] FOREIGN KEY ([ReportadoId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Reportes_Usuarios_ReportanteId] FOREIGN KEY ([ReportanteId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Reportes_Viajes_ViajeId] FOREIGN KEY ([ViajeId]) REFERENCES [Viajes] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE TABLE [Reservas] (
        [Id] int NOT NULL IDENTITY,
        [ViajeId] int NOT NULL,
        [PasajeroId] int NOT NULL,
        [CantidadLugares] int NOT NULL,
        [Estado] int NOT NULL,
        [FechaReserva] datetime2 NOT NULL,
        CONSTRAINT [PK_Reservas] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Reservas_Usuarios_PasajeroId] FOREIGN KEY ([PasajeroId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Reservas_Viajes_ViajeId] FOREIGN KEY ([ViajeId]) REFERENCES [Viajes] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE INDEX [IX_Calificaciones_CalificadoId] ON [Calificaciones] ([CalificadoId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE INDEX [IX_Calificaciones_CalificadorId] ON [Calificaciones] ([CalificadorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE INDEX [IX_Calificaciones_ViajeId] ON [Calificaciones] ([ViajeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE INDEX [IX_Notificaciones_UsuarioId] ON [Notificaciones] ([UsuarioId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE INDEX [IX_Notificaciones_ViajeId] ON [Notificaciones] ([ViajeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE INDEX [IX_Reportes_ReportadoId] ON [Reportes] ([ReportadoId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE INDEX [IX_Reportes_ReportanteId] ON [Reportes] ([ReportanteId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE INDEX [IX_Reportes_ViajeId] ON [Reportes] ([ViajeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE INDEX [IX_Reservas_PasajeroId] ON [Reservas] ([PasajeroId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE INDEX [IX_Reservas_ViajeId] ON [Reservas] ([ViajeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Usuarios_CorreoInstitucional] ON [Usuarios] ([CorreoInstitucional]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Usuarios_Matricula] ON [Usuarios] ([Matricula]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Vehiculos_Placas] ON [Vehiculos] ([Placas]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE INDEX [IX_Vehiculos_UsuarioId] ON [Vehiculos] ([UsuarioId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE INDEX [IX_Viajes_ConductorId] ON [Viajes] ([ConductorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    CREATE INDEX [IX_Viajes_VehiculoId] ON [Viajes] ([VehiculoId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108011902_Inicial'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261108011902_Inicial', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108024310_V2BlaBlaCar'
)
BEGIN
    CREATE TABLE [Mensajes] (
        [Id] int NOT NULL IDENTITY,
        [ViajeId] int NOT NULL,
        [ReservaId] int NULL,
        [RemitenteId] int NOT NULL,
        [Texto] nvarchar(1000) NOT NULL,
        [Fecha] datetime2 NOT NULL,
        CONSTRAINT [PK_Mensajes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Mensajes_Reservas_ReservaId] FOREIGN KEY ([ReservaId]) REFERENCES [Reservas] ([Id]) ON DELETE SET NULL,
        CONSTRAINT [FK_Mensajes_Usuarios_RemitenteId] FOREIGN KEY ([RemitenteId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Mensajes_Viajes_ViajeId] FOREIGN KEY ([ViajeId]) REFERENCES [Viajes] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108024310_V2BlaBlaCar'
)
BEGIN
    CREATE TABLE [RutasFavoritas] (
        [Id] int NOT NULL IDENTITY,
        [UsuarioId] int NOT NULL,
        [Origen] nvarchar(150) NOT NULL,
        [Destino] nvarchar(150) NOT NULL,
        CONSTRAINT [PK_RutasFavoritas] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RutasFavoritas_Usuarios_UsuarioId] FOREIGN KEY ([UsuarioId]) REFERENCES [Usuarios] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108024310_V2BlaBlaCar'
)
BEGIN
    CREATE INDEX [IX_Mensajes_RemitenteId] ON [Mensajes] ([RemitenteId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108024310_V2BlaBlaCar'
)
BEGIN
    CREATE INDEX [IX_Mensajes_ReservaId] ON [Mensajes] ([ReservaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108024310_V2BlaBlaCar'
)
BEGIN
    CREATE INDEX [IX_Mensajes_ViajeId] ON [Mensajes] ([ViajeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108024310_V2BlaBlaCar'
)
BEGIN
    CREATE UNIQUE INDEX [IX_RutasFavoritas_UsuarioId_Origen_Destino] ON [RutasFavoritas] ([UsuarioId], [Origen], [Destino]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108024310_V2BlaBlaCar'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261108024310_V2BlaBlaCar', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108040340_V3Credencial'
)
BEGIN
    ALTER TABLE [Usuarios] ADD [Carrera] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108040340_V3Credencial'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261108040340_V3Credencial', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109010245_V4VerificacionCorreo'
)
BEGIN
    ALTER TABLE [Usuarios] ADD [CorreoVerificado] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109010245_V4VerificacionCorreo'
)
BEGIN
    ALTER TABLE [Usuarios] ADD [FechaVerificacionCorreo] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109010245_V4VerificacionCorreo'
)
BEGIN
    UPDATE Usuarios SET CorreoVerificado = 1;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109010245_V4VerificacionCorreo'
)
BEGIN
    CREATE TABLE [VerificacionesCorreo] (
        [Id] int NOT NULL IDENTITY,
        [UsuarioId] int NOT NULL,
        [CodigoHash] nvarchar(64) NOT NULL,
        [Proposito] nvarchar(50) NOT NULL,
        [FechaCreacion] datetime2 NOT NULL,
        [FechaExpiracion] datetime2 NOT NULL,
        [Intentos] int NOT NULL,
        [Usado] bit NOT NULL,
        [FechaUso] datetime2 NULL,
        CONSTRAINT [PK_VerificacionesCorreo] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_VerificacionesCorreo_Usuarios_UsuarioId] FOREIGN KEY ([UsuarioId]) REFERENCES [Usuarios] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109010245_V4VerificacionCorreo'
)
BEGIN
    CREATE INDEX [IX_VerificacionesCorreo_UsuarioId] ON [VerificacionesCorreo] ([UsuarioId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109010245_V4VerificacionCorreo'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261109010245_V4VerificacionCorreo', N'8.0.11');
END;
GO

COMMIT;
GO

/*
  Índices de rendimiento para Azure SQL / SQL Server.
  Se ejecutan al final, cuando todas las tablas (incluida dbo.Mensajes) ya existen.
  Es idempotente: puede ejecutarse varias veces sin error.
*/

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Viajes_BusquedaProduccion' AND object_id = OBJECT_ID(N'dbo.Viajes'))
BEGIN
    CREATE INDEX IX_Viajes_BusquedaProduccion
        ON dbo.Viajes (Estado, FechaHoraSalida, LugaresDisponibles)
        INCLUDE (Origen, Destino, Aportacion, ConductorId, VehiculoId);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Mensajes_Viaje_Fecha' AND object_id = OBJECT_ID(N'dbo.Mensajes'))
BEGIN
    CREATE INDEX IX_Mensajes_Viaje_Fecha
        ON dbo.Mensajes (ViajeId, Fecha DESC)
        INCLUDE (RemitenteId, Texto, ReservaId);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notificaciones_Usuario_Fecha' AND object_id = OBJECT_ID(N'dbo.Notificaciones'))
BEGIN
    CREATE INDEX IX_Notificaciones_Usuario_Fecha
        ON dbo.Notificaciones (UsuarioId, Fecha DESC)
        INCLUDE (Leida, Tipo, ViajeId);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Reservas_Viaje_Estado' AND object_id = OBJECT_ID(N'dbo.Reservas'))
BEGIN
    CREATE INDEX IX_Reservas_Viaje_Estado
        ON dbo.Reservas (ViajeId, Estado)
        INCLUDE (PasajeroId, CantidadLugares, FechaReserva);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Reservas_Pasajero_Fecha' AND object_id = OBJECT_ID(N'dbo.Reservas'))
BEGIN
    CREATE INDEX IX_Reservas_Pasajero_Fecha
        ON dbo.Reservas (PasajeroId, FechaReserva DESC)
        INCLUDE (ViajeId, Estado, CantidadLugares);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Calificaciones_Calificado' AND object_id = OBJECT_ID(N'dbo.Calificaciones'))
BEGIN
    CREATE INDEX IX_Calificaciones_Calificado
        ON dbo.Calificaciones (CalificadoId)
        INCLUDE (Puntuacion, Fecha, CalificadorId, Comentario);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Reportes_Reportante_Fecha' AND object_id = OBJECT_ID(N'dbo.Reportes'))
BEGIN
    CREATE INDEX IX_Reportes_Reportante_Fecha
        ON dbo.Reportes (ReportanteId, Fecha DESC)
        INCLUDE (ReportadoId, Estado, Motivo);
END;
GO

