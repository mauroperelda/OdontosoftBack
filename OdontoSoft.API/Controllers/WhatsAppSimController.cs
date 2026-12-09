using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using OdontoSoft.Application.Services;
using System.Threading.Tasks;

namespace OdontoSoft.API.Controllers
{
  /// <summary>
  /// Herramienta de desarrollo: simula la respuesta del paciente para poder
  /// probar el circuito completo sin depender de que Meta habilite el envío
  /// (la cuenta sin verificar sólo puede mandar a los destinatarios de prueba,
  /// y esa lista sólo se carga desde el panel).
  ///
  /// Sólo existe en Development: en cualquier otro ambiente devuelve 404.
  /// Con <c>WhatsApp:Provider = "Fake"</c> el envío también se simula, así
  /// que el flujo se ve completo en la app sin salir un solo WhatsApp.
  /// </summary>
  [ApiController]
  [Authorize]
  [Route("api/whatsapp/simular")]
  public class WhatsAppSimController : ControllerBase
  {
    private readonly INotificacionTurnoServices _notificacionTurnoServices;
    private readonly IHostEnvironment _env;

    public WhatsAppSimController(
      INotificacionTurnoServices notificacionTurnoServices,
      IHostEnvironment env)
    {
      _notificacionTurnoServices = notificacionTurnoServices;
      _env = env;
    }

    /// <summary>
    /// POST /api/whatsapp/simular/respuesta?telefono=5491133334444&amp;respuesta=SI
    ///
    /// Simula que el paciente respondió el recordatorio: aplica el mismo
    /// código que el webhook de Meta (confirmar / cancelar) y devuelve lo que
    /// se le respondería.
    /// </summary>
    [HttpPost("respuesta")]
    public async Task<IActionResult> Respuesta(
      [FromQuery] string telefono,
      [FromQuery] string? respuesta = null,
      [FromQuery] string? boton = null)
    {
      if (!_env.IsDevelopment())
        return NotFound();

      var resultado = _notificacionTurnoServices.ProcesarRespuestaDelPaciente(
        telefono,
        respuesta,
        boton);

      if (resultado.Atendido && !string.IsNullOrWhiteSpace(resultado.Mensaje))
      {
        await _notificacionTurnoServices.EnviarRespuestaAsync(telefono, resultado.Mensaje!);
      }

      return Ok(new
      {
        atendido = resultado.Atendido,
        turnoId = resultado.TurnoId,
        mensaje = resultado.Mensaje,
        error = resultado.Error,
      });
    }
  }
}
