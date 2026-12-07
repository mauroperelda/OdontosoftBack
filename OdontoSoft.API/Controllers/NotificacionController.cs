using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OdontoSoft.Application.Services;
using OdontoSoft.Contracts.Dtos;
using OdontoSoft.Infrastructure.Http;
using System.Collections.Generic;
using System.Linq;

namespace OdontoSoft.API.Controllers
{
  /// <summary>
  /// Estado de los avisos de WhatsApp de los turnos (la outbox).
  /// Sirve para que el front muestre si el recordatorio quedó pendiente,
  /// se envió o falló, y para reintentar el envío a mano.
  /// </summary>
  [ApiController]
  [Authorize]
  [Route("api/[controller]")]
  public class NotificacionController : ControllerBase
  {
    private readonly INotificacionTurnoServices _notificacionTurnoServices;

    public NotificacionController(INotificacionTurnoServices notificacionTurnoServices)
    {
      _notificacionTurnoServices = notificacionTurnoServices;
    }

    // GET api/notificacion/GetByTurno/5
    [HttpGet("GetByTurno/{turnoId}")]
    public ActionResult<IEnumerable<NotificacionTurnoDto>> GetByTurno(int turnoId)
    {
      var lista = _notificacionTurnoServices.GetByTurno(turnoId)
        .Select(n => new NotificacionTurnoDto(n))
        .ToList();
      return Ok(lista);
    }

    // POST api/notificacion/Reintentar/5
    // Manda ahora una notificación que quedó pendiente o con error.
    [HttpPost("Reintentar/{id}")]
    public IActionResult Reintentar(int id)
    {
      var result = _notificacionTurnoServices.Reintentar(id);
      if (!result.IsSuccess) return ApiErrorResponse.BadRequest(result.Error ?? "No se pudo enviar la notificación.");
      return Ok(new { message = "Notificación enviada." });
    }
  }
}
