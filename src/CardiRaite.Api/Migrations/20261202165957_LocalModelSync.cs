using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardiRaite.Api.Migrations
{
    /// <inheritdoc />
    public partial class LocalModelSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Algunas bases locales tienen V2 registrada, pero la tabla
            // Mensajes no fue creada (la migración fue modificada después
            // de aplicarse). Reparar solo esa ausencia sin borrar datos.
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[Mensajes]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Mensajes]
    (
        [Id] int NOT NULL IDENTITY,
        [ViajeId] int NOT NULL,
        [ReservaId] int NULL,
        [RemitenteId] int NOT NULL,
        [Texto] nvarchar(1000) NOT NULL,
        [Fecha] datetime2 NOT NULL,
        CONSTRAINT [PK_Mensajes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Mensajes_Reservas_ReservaId]
            FOREIGN KEY ([ReservaId]) REFERENCES [dbo].[Reservas] ([Id]) ON DELETE SET NULL,
        CONSTRAINT [FK_Mensajes_Usuarios_RemitenteId]
            FOREIGN KEY ([RemitenteId]) REFERENCES [dbo].[Usuarios] ([Id]),
        CONSTRAINT [FK_Mensajes_Viajes_ViajeId]
            FOREIGN KEY ([ViajeId]) REFERENCES [dbo].[Viajes] ([Id])
    );
    CREATE INDEX [IX_Mensajes_ReservaId] ON [dbo].[Mensajes] ([ReservaId]);
    CREATE INDEX [IX_Mensajes_RemitenteId] ON [dbo].[Mensajes] ([RemitenteId]);
    CREATE INDEX [IX_Mensajes_ViajeId] ON [dbo].[Mensajes] ([ViajeId]);
END;");

            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Calificaciones_Viajes_ViajeId')
    ALTER TABLE [dbo].[Calificaciones] DROP CONSTRAINT [FK_Calificaciones_Viajes_ViajeId];
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Mensajes_Viajes_ViajeId')
    ALTER TABLE [dbo].[Mensajes] DROP CONSTRAINT [FK_Mensajes_Viajes_ViajeId];");

            migrationBuilder.AddForeignKey(
                name: "FK_Calificaciones_Viajes_ViajeId",
                table: "Calificaciones",
                column: "ViajeId",
                principalTable: "Viajes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Mensajes_Viajes_ViajeId",
                table: "Mensajes",
                column: "ViajeId",
                principalTable: "Viajes",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Calificaciones_Viajes_ViajeId",
                table: "Calificaciones");

            migrationBuilder.DropForeignKey(
                name: "FK_Mensajes_Viajes_ViajeId",
                table: "Mensajes");

            migrationBuilder.AddForeignKey(
                name: "FK_Calificaciones_Viajes_ViajeId",
                table: "Calificaciones",
                column: "ViajeId",
                principalTable: "Viajes",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Mensajes_Viajes_ViajeId",
                table: "Mensajes",
                column: "ViajeId",
                principalTable: "Viajes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
