using Microsoft.Extensions.Logging;

using OdontoSoft.Application.Abstractions;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Application.Services.Base;

namespace OdontoSoft.Application.Services {
  public partial class TurnoServices : BaseServices, ITurnoServices
  {
    private readonly INotificacionTurnoServices _notificacionTurnoServices;

    public TurnoServices(
      ILogger<TurnoServices> logger,
      IUnitOfWork unitOfWork,
      ICurrentUser authenticatedUser,
      INotificacionTurnoServices notificacionTurnoServices) : base(logger, unitOfWork, authenticatedUser)
    {
      _notificacionTurnoServices = notificacionTurnoServices;
    }
  }
}