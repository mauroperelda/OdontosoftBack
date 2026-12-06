using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OdontoSoft.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddHistoriaClinicaAnamnesis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Dictionary<string, bool?>>(
                name: "anormalidad",
                table: "historia_clinica",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<Dictionary<string, bool?>>(
                name: "antecedentes_medicos_grid",
                table: "historia_clinica",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "calma_con_algo",
                table: "historia_clinica",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "clinica_derivacion",
                table: "historia_clinica",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Dictionary<string, bool?>>(
                name: "dificultad",
                table: "historia_clinica",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "estado_higiene_bucal",
                table: "historia_clinica",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "firma_base64",
                table: "historia_clinica",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "firma_fecha",
                table: "historia_clinica",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "interrogatorio_completo",
                table: "historia_clinica",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<Dictionary<string, bool?>>(
                name: "lesiones",
                table: "historia_clinica",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "medico_clinico",
                table: "historia_clinica",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "momentos_azucar_diarios",
                table: "historia_clinica",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "movilidad_dentaria",
                table: "historia_clinica",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Dictionary<string, bool?>>(
                name: "otros_antecedentes_respuestas",
                table: "historia_clinica",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<Dictionary<string, bool?>>(
                name: "sintomas",
                table: "historia_clinica",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "sitio_movilidad_dentaria",
                table: "historia_clinica",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "traumatismos",
                table: "historia_clinica",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "anormalidad",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "antecedentes_medicos_grid",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "calma_con_algo",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "clinica_derivacion",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "dificultad",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "estado_higiene_bucal",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "firma_base64",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "firma_fecha",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "interrogatorio_completo",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "lesiones",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "medico_clinico",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "momentos_azucar_diarios",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "movilidad_dentaria",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "otros_antecedentes_respuestas",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "sintomas",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "sitio_movilidad_dentaria",
                table: "historia_clinica");

            migrationBuilder.DropColumn(
                name: "traumatismos",
                table: "historia_clinica");
        }
    }
}
