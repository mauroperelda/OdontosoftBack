using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OdontoSoft.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUsuarioIdToProfesional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "usuario_id",
                table: "profesional",
                type: "integer",
                nullable: true);

            // Un profesional puede estar vinculado como máximo a un usuario de
            // la base de identidad. Único sobre una columna nullable: en
            // PostgreSQL permite N profesionales sin usuario (usuario_id NULL)
            // e impide que dos profesionales apunten al mismo login.
            migrationBuilder.CreateIndex(
                name: "ux_profesional_usuario_id",
                table: "profesional",
                column: "usuario_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_profesional_usuario_id",
                table: "profesional");

            migrationBuilder.DropColumn(
                name: "usuario_id",
                table: "profesional");
        }
    }
}
