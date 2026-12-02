using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardiRaite.Api.Migrations
{
    /// <inheritdoc />
    public partial class V3Credencial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Carrera",
                table: "Usuarios",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Carrera",
                table: "Usuarios");
        }
    }
}
