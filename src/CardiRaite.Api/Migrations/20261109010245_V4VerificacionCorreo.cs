using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardiRaite.Api.Migrations
{
    /// <inheritdoc />
    public partial class V4VerificacionCorreo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CorreoVerificado",
                table: "Usuarios",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaVerificacionCorreo",
                table: "Usuarios",
                type: "datetime2",
                nullable: true);

            // Los usuarios que YA existen se registraron con la regla
            // anterior: bastaba con un correo institucional para crear
            // la cuenta. Para no dejarlos bloqueados fuera de su cuenta
            // (no pueden verificar un registro que ya hicieron), se les
            // marca el correo como verificado. Solo los registros
            // nuevos, a partir de esta versión, pasan por el código
            // de 6 dígitos.
            migrationBuilder.Sql("UPDATE Usuarios SET CorreoVerificado = 1;");

            migrationBuilder.CreateTable(
                name: "VerificacionesCorreo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    CodigoHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Proposito = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FechaExpiracion = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Intentos = table.Column<int>(type: "int", nullable: false),
                    Usado = table.Column<bool>(type: "bit", nullable: false),
                    FechaUso = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VerificacionesCorreo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VerificacionesCorreo_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VerificacionesCorreo_UsuarioId",
                table: "VerificacionesCorreo",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VerificacionesCorreo");

            migrationBuilder.DropColumn(
                name: "CorreoVerificado",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "FechaVerificacionCorreo",
                table: "Usuarios");
        }
    }
}
