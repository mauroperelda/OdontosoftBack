using OdontoSoft.Contracts.Dtos;
using OdontoSoft.Application.Common;

namespace OdontoSoft.Application.Services;

/// <summary>
/// Lógica de negocio de Pacientes.
/// </summary>
public interface IPacienteServices
{
  /// <summary>
  /// Valida que no exista otro paciente con el mismo DNI. Si excludePacienteId
  /// se pasa, se ignora ese paciente (útil en Update).
  /// </summary>
  Task<ServiceResult> ValidarDniUnicoAsync(string dni, int? excludePacienteId = null);

  /// <summary>
  /// Normaliza y valida el dato de obra social del paciente.
  ///
  /// - Si el paciente no tiene obra social, se limpian el id y el nombre.
  /// - Si tiene y viene el id del catálogo, el nombre se resuelve desde el
  ///   catálogo (el texto que manda el front sólo cuenta cuando la obra
  ///   social se cargó a mano y no existe en el catálogo).
  /// - Si tiene y no viene id, el nombre es obligatorio (carga manual).
  ///
  /// Normaliza el DTO en el lugar (muta el VM) para que el controller
  /// pueda mapearlo tal cual contra la entidad.
  /// </summary>
  ServiceResult NormalizarObraSocial(PacienteDto vm);
}
