using OdontoSoft.Infrastructure.DAL;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace OdontoSoft.Infrastructure.Repository
{
  /// <summary>
  /// Parte "custom" del repositorio de obras sociales. La parte generada
  /// (herencia de GenericRepository) vive en Repository/Generated.
  ///
  /// Acá se pueden agregar métodos propios del dominio; la interfaz
  /// <see cref="IObraSocialRepository"/> hay que modificarla en tandem.
  /// </summary>
  public partial class ObraSocialRepository : GenericRepository<ObraSocial>, IObraSocialRepository
  {
    // Ejemplo de override de un método existente:
    // public override IQueryable<ObraSocial> AllForBrowser()
    // {
    //     return base.AllForBrowser().OrderBy(x => x.Nombre);
    // }
  }
}
