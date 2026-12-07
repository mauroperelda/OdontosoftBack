using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OdontoSoft.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddImagenContenidoYCategoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "ruta_archivo",
                table: "imagen_paciente",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<string>(
                name: "categoria",
                table: "imagen_paciente",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "contenido",
                table: "imagen_paciente",
                type: "bytea",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "categoria",
                table: "imagen_paciente");

            migrationBuilder.DropColumn(
                name: "contenido",
                table: "imagen_paciente");

            migrationBuilder.AlterColumn<string>(
                name: "ruta_archivo",
                table: "imagen_paciente",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);
        }
    }
}
