using OdontoSoft.Application.Common;

namespace OdontoSoft.Application.Services;

/// <summary>
/// Lógica de negocio del catálogo de obras sociales.
/// </summary>
public interface IObraSocialServices
{
  /// <summary>
  /// Valida que no exista otra obra social con el mismo nombre. Si
  /// excludeObraSocialId se pasa, se ignora esa obra social (útil en Update).
  /// </summary>
  Task<ServiceResult> ValidarNombreUnicoAsync(string nombre, int? excludeObraSocialId = null);
}
