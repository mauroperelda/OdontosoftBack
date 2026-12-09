using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OdontoSoft.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RemoveEstadosAusenteRealizadoEnCurso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // La agenda maneja sólo tres estados: Pendiente, Confirmado y
            // Cancelado. Los turnos que todavía usaran los estados que se
            // eliminan pasan a "Pendiente" (el turno queda sin confirmar).
            migrationBuilder.Sql(@"
                UPDATE turno
                SET estado_turno_id = (SELECT id FROM estado_turno WHERE lower(nombre) = 'pendiente')
                WHERE estado_turno_id IN (
                    SELECT id FROM estado_turno
                    WHERE lower(nombre) IN ('ausente', 'realizado', 'en curso')
                );

                DELETE FROM estado_turno
                WHERE lower(nombre) IN ('ausente', 'realizado', 'en curso');
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                INSERT INTO estado_turno (nombre, color_hex, disabled)
                VALUES ('Ausente', '#6C757D', false),
                       ('Realizado', '#007BFF', false),
                       ('En curso', '#6F42C1', false);
            ");
        }
    }
}
