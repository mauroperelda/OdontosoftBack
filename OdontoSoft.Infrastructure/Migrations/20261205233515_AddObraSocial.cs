using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace OdontoSoft.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddObraSocial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "obra_social_id",
                table: "paciente",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "obra_social_nombre",
                table: "paciente",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "tiene_obra_social",
                table: "paciente",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "obra_social",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nombre = table.Column<string>(type: "text", nullable: false),
                    disabled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_obra_social", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_paciente_obra_social_id",
                table: "paciente",
                column: "obra_social_id");

            migrationBuilder.AddForeignKey(
                name: "fk_paciente_obra_social_obra_social_id",
                table: "paciente",
                column: "obra_social_id",
                principalTable: "obra_social",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Seed del catálogo con las obras sociales más usadas, para que el
            // combo del front (GET /api/obraSocial/GetAll) arranque poblado.
            //
            // Va como SQL y no como HasData a propósito: el catálogo es
            // editable por el usuario (agrega, renombra, da de baja), y con
            // HasData la próxima migration intentaría "restaurar" los
            // valores originales del seed. Con SQL el catálogo queda como
            // datos de referencia que nadie pisa.
            migrationBuilder.Sql(@"
INSERT INTO obra_social (nombre, disabled) VALUES
    ('PAMI', false),
    ('Swiss Medical', false),
    ('Galenos', false),
    ('OSDE', false),
    ('Sancor Seguros', false),
    ('Omint', false),
    ('Medicus', false),
    ('Capital Medicina', false),
    ('DKV Seguros', false),
    ('Hospital Italiano', false);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_paciente_obra_social_obra_social_id",
                table: "paciente");

            migrationBuilder.DropTable(
                name: "obra_social");

            migrationBuilder.DropIndex(
                name: "ix_paciente_obra_social_id",
                table: "paciente");

            migrationBuilder.DropColumn(
                name: "obra_social_id",
                table: "paciente");

            migrationBuilder.DropColumn(
                name: "obra_social_nombre",
                table: "paciente");

            migrationBuilder.DropColumn(
                name: "tiene_obra_social",
                table: "paciente");
        }
    }
}
