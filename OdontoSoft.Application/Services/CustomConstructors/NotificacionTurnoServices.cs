using Microsoft.Extensions.Logging;
using OdontoSoft.Application.Abstractions;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Application.Services.Base;

namespace OdontoSoft.Application.Services {
  public partial class NotificacionTurnoServices : BaseServices, INotificacionTurnoServices
  {
    private readonly IWhatsAppSender _whatsAppSender;

    public NotificacionTurnoServices(
      ILogger<NotificacionTurnoServices> logger,
      IUnitOfWork unitOfWork,
      ICurrentUser authenticatedUser,
      IWhatsAppSender whatsAppSender) : base(logger, unitOfWork, authenticatedUser)
    {
      _whatsAppSender = whatsAppSender;
    }
  }
}
