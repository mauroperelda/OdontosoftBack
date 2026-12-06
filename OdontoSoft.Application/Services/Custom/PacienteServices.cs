using Microsoft.Extensions.Logging;
using OdontoSoft.Application.Abstractions;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Application.Common;
using OdontoSoft.Contracts.Dtos;

using OdontoSoft.Application.Services.Base;

namespace OdontoSoft.Application.Services;

/// <summary>
/// Lógica de negocio de Pacientes. Hoy la validación de DNI único
/// termina como un DbUpdateException con SqlState 23505 que captura
/// ApiErrorResponse.FromException; este service permite chequearlo
/// antes del INSERT para devolver un 400 con field-keyed error.
/// </summary>
public partial class PacienteServices
{
  public Task<ServiceResult> ValidarDniUnicoAsync(string dni, int? excludePacienteId = null)
  {
    if (string.IsNullOrWhiteSpace(dni))
      return Task.FromResult(ServiceResult.Fail("El DNI es obligatorio."));

    var query = _unitOfWork.PacienteRepository.GetAllEnabled()
        .Where(p => p.Dni == dni);

    if (excludePacienteId.HasValue)
      query = query.Where(p => p.Id != excludePacienteId.Value);

    var exists = query.Any();
    if (exists)
    {
      return Task.FromResult(ServiceResult.Fail(
          $"Ya existe un paciente con DNI {dni}.",
          new Dictionary<string, string> { ["Dni"] = $"Ya existe un paciente con DNI {dni}." }));
    }
    return Task.FromResult(ServiceResult.Ok());
  }

  /// <summary>
  /// Normaliza el dato de obra social del paciente y deja el VM listo para
  /// mapearlo contra la entidad.
  ///
  /// El nombre de la obra social se guarda desnormalizado en el paciente
  /// (columna obra_social_nombre) para poder mostrarlo sin depender de un
  /// Include de la navegación. Cuando la obra social viene del catálogo, el
  /// nombre lo pone el servidor: el del catálogo, no el que mandó el front.
  /// </summary>
  public ServiceResult NormalizarObraSocial(PacienteDto vm)
  {
    if (!vm.TieneObraSocial)
    {
      // Sin obra social no puede quedar el id ni el nombre colgando.
      vm.ObraSocialId = null;
      vm.ObraSocialNombre = null;
      return ServiceResult.Ok();
    }

    if (vm.ObraSocialId.HasValue)
    {
      var obra = _unitOfWork.ObraSocialRepository.GetById(vm.ObraSocialId.Value);
      if (obra == null)
      {
        var mensaje = "La obra social seleccionada no existe.";
        return ServiceResult.Fail(mensaje,
          new Dictionary<string, string> { ["ObraSocialId"] = mensaje });
      }

      vm.ObraSocialNombre = obra.Nombre;
      return ServiceResult.Ok();
    }

    if (string.IsNullOrWhiteSpace(vm.ObraSocialNombre))
    {
      const string mensaje = "Indicá la obra social del paciente.";
      return ServiceResult.Fail(mensaje,
        new Dictionary<string, string> { ["ObraSocialNombre"] = mensaje });
    }

    vm.ObraSocialNombre = vm.ObraSocialNombre.Trim();
    return ServiceResult.Ok();
  }
}
