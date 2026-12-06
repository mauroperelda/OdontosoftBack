using OdontoSoft.Application.Common;

namespace OdontoSoft.Application.Services;

/// <summary>
/// Lógica de negocio del catálogo de obras sociales. La validación de
/// nombre único termina como un DbUpdateException con SqlState 23505 que
/// captura ApiErrorResponse.FromException; este service permite chequearlo
/// antes del INSERT para devolver un 400 con field-keyed error.
/// </summary>
public partial class ObraSocialServices
{
  public Task<ServiceResult> ValidarNombreUnicoAsync(string nombre, int? excludeObraSocialId = null)
  {
    if (string.IsNullOrWhiteSpace(nombre))
      return Task.FromResult(ServiceResult.Fail("El nombre de la obra social es obligatorio."));

    var query = _unitOfWork.ObraSocialRepository.GetAllEnabled()
        .Where(o => o.Nombre.ToLower() == nombre.Trim().ToLower());

    if (excludeObraSocialId.HasValue)
      query = query.Where(o => o.Id != excludeObraSocialId.Value);

    var exists = query.Any();
    if (exists)
    {
      var mensaje = $"Ya existe una obra social con el nombre {nombre.Trim()}.";
      return Task.FromResult(ServiceResult.Fail(
          mensaje,
          new Dictionary<string, string> { ["Nombre"] = mensaje }));
    }
    return Task.FromResult(ServiceResult.Ok());
  }
}
