using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OdontoSoft.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CascadeNotificacionTurno : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_notificacion_turno_paciente_paciente_id",
                table: "notificacion_turno");

            migrationBuilder.DropForeignKey(
                name: "fk_notificacion_turno_turno_turno_id",
                table: "notificacion_turno");

            migrationBuilder.AddForeignKey(
                name: "fk_notificacion_turno_paciente_paciente_id",
                table: "notificacion_turno",
                column: "paciente_id",
                principalTable: "paciente",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_notificacion_turno_turno_turno_id",
                table: "notificacion_turno",
                column: "turno_id",
                principalTable: "turno",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_notificacion_turno_paciente_paciente_id",
                table: "notificacion_turno");

            migrationBuilder.DropForeignKey(
                name: "fk_notificacion_turno_turno_turno_id",
                table: "notificacion_turno");

            migrationBuilder.AddForeignKey(
                name: "fk_notificacion_turno_paciente_paciente_id",
                table: "notificacion_turno",
                column: "paciente_id",
                principalTable: "paciente",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_notificacion_turno_turno_turno_id",
                table: "notificacion_turno",
                column: "turno_id",
                principalTable: "turno",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
