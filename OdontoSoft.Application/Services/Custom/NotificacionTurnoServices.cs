using Microsoft.Extensions.Logging;
using OdontoSoft.Application.Abstractions;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Application.Common;
using OdontoSoft.Application.Services.Base;
using OdontoSoft.Domain.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OdontoSoft.Application.Services
{
  public partial class NotificacionTurnoServices : BaseServices, INotificacionTurnoServices
  {
    public const string TIPO_RECORDATORIO = "Recordatorio24h";
    public const string ESTADO_PENDIENTE = "Pendiente";
    public const string ESTADO_ENVIADO = "Enviado";
    public const string ESTADO_ERROR = "Error";

    /// <summary>
    /// Cada cuánto se reintenta un aviso que quedó esperando que Meta apruebe
    /// la plantilla (o que falló por una causa que puede revertirse).
    /// </summary>
    public const int REINTENTO_MINUTOS = 15;

    /// <summary>
    /// Programa el recordatorio de WhatsApp de 24 h antes del turno.
    /// No manda nada: deja la fila en la outbox y el worker la despacha.
    /// </summary>
    public NotificacionTurno? ProgramarRecordatorio(Turno turno)
    {
      if (turno == null) return null;
      if (!turno.EnviarRecordatorioWhatsApp) return null;

      // Ya hay uno pendiente del mismo tipo → no duplicamos.
      var existente = _unitOfWork.NotificacionTurnoRepository.GetPendientePorTurno(turno.Id, TIPO_RECORDATORIO);
      if (existente != null) return existente;

      var paciente = turno.Paciente ?? _unitOfWork.PacienteRepository.GetById(turno.PacienteId);
      var telefono = NormalizarWhatsApp(paciente?.Celular);
      if (string.IsNullOrEmpty(telefono))
      {
        _logger.LogWarning(
          "Turno {TurnoId}: se pidió recordatorio de WhatsApp pero el paciente {PacienteId} no tiene celular cargado.",
          turno.Id, turno.PacienteId);
        return null;
      }

      // 24 h antes del turno. Si el turno ya está a menos de 24 h, el
      // recordatorio se manda en la próxima vuelta del worker (ahora).
      var programada = turno.HoraInicio.AddHours(-24);
      if (programada < DateTime.Now) programada = DateTime.Now;

      var nombre = $"{paciente?.Nombre ?? ""} {paciente?.Apellido ?? ""}".Trim();
      var fecha = turno.HoraInicio.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
      var hora = turno.HoraInicio.ToString("HH:mm", CultureInfo.InvariantCulture);
      var sede = turno.Ubicacion?.Nombre ?? "el consultorio";

      var notificacion = new NotificacionTurno
      {
        TurnoId = turno.Id,
        PacienteId = turno.PacienteId,
        Tipo = TIPO_RECORDATORIO,
        Telefono = telefono,
        // La plantilla la define el proveedor (configuración). Es obligatoria:
        // un recordatorio cae fuera de la ventana de 24 h de atención y Meta
        // rechaza el texto libre.
        Plantilla = _whatsAppSender.PlantillaRecordatorio,
        Mensaje = $"Hola {nombre}, te recordamos tu turno del {fecha} a las {hora} en {sede}. Respondé SI para confirmar tu asistencia. Gracias.",
        Estado = ESTADO_PENDIENTE,
        Intentos = 0,
        FechaProgramada = programada,
      };

      _unitOfWork.NotificacionTurnoRepository.Add(notificacion);
      _unitOfWork.Save();

      _logger.LogInformation(
        "Turno {TurnoId}: recordatorio de WhatsApp programado para el {Programada:dd/MM/yyyy HH:mm} (tel. {Telefono}).",
        turno.Id, programada, telefono);

      return notificacion;
    }

    /// <summary>
    /// Envía las notificaciones pendientes cuya fecha ya venció. Es lo que
    /// llama el worker en background (y también el endpoint de reintento).
    /// </summary>
    public int EnviarPendientesVencidos()
    {
      if (!_whatsAppSender.EstaConfigurado)
      {
        _logger.LogWarning(
          "WhatsApp: no hay credenciales configuradas ({Proveedor}). Las notificaciones quedan pendientes.",
          _whatsAppSender.Nombre);
        return 0;
      }

      var ahora = DateTime.Now;
      var pendientes = _unitOfWork.NotificacionTurnoRepository.GetPendientesVencidos(ahora);
      if (pendientes.Count == 0) return 0;

      foreach (var notificacion in pendientes)
      {
        Enviar(notificacion);
      }

      _unitOfWork.Save();
      return pendientes.Count;
    }

    /// <summary>Reintenta el envío de una notificación puntual.</summary>
    public ServiceResult Reintentar(int notificacionId)
    {
      var notificacion = _unitOfWork.NotificacionTurnoRepository.GetById(notificacionId);
      if (notificacion == null)
        return ServiceResult.Fail("Notificación no encontrada.");

      if (notificacion.Estado == ESTADO_ENVIADO)
        return ServiceResult.Fail("La notificación ya fue enviada.");

      if (!_whatsAppSender.EstaConfigurado)
        return ServiceResult.Fail("WhatsApp no está configurado (faltan las credenciales del proveedor).");

      notificacion.Estado = ESTADO_PENDIENTE;
      notificacion.FechaProgramada = DateTime.Now;
      Enviar(notificacion);
      _unitOfWork.Save();

      if (notificacion.Estado == ESTADO_ERROR)
        return ServiceResult.Fail(notificacion.UltimoError ?? "No se pudo enviar el mensaje.");

      return ServiceResult.Ok();
    }

    public IReadOnlyList<NotificacionTurno> GetByTurno(int turnoId)
    {
      return _unitOfWork.NotificacionTurnoRepository.GetByTurnoId(turnoId).ToList();
    }

    /// <summary>
    /// Botones de respuesta rápida del recordatorio. Los títulos tienen que
    /// coincidir con los de la plantilla en Meta; el "id" es lo que vuelve
    /// en el webhook cuando el paciente aprieta uno.
    /// </summary>
    private static readonly List<WhatsAppBoton> BotonesConfirmacion = new()
    {
      new WhatsAppBoton { Titulo = "Confirmar", Id = "confirmar" },
      new WhatsAppBoton { Titulo = "No puedo", Id = "reagendar" },
    };

    /// <summary>
    /// Envía una notificación y deja el registro con el resultado.
    /// No hace Save: el caller decide el momento del commit.
    /// </summary>
    private void Enviar(NotificacionTurno notificacion)
    {
      // Los datos del mensaje se toman del turno en el momento del envío
      // (no de lo que quedó guardado al agendar): si el turno se editó
      // entre medio, el aviso sale con la fecha y la sede de ahora.
      var turno = _unitOfWork.TurnoRepository.GetByTurnoId(notificacion.TurnoId);
      var inicio = turno?.HoraInicio ?? notificacion.FechaProgramada.AddHours(24);
      var nombre = $"{turno?.Paciente?.Nombre ?? ""} {turno?.Paciente?.Apellido ?? ""}".Trim();
      var fecha = inicio.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
      var hora = inicio.ToString("HH:mm", CultureInfo.InvariantCulture);
      var sede = turno?.Ubicacion?.Nombre ?? "el consultorio";

      // El texto completo (para el log y para los proveedores que no usan
      // plantilla). La plantilla de Meta arma el mismo texto con variables
      // separadas, para no repetir las frases fijas de la plantilla.
      var texto = $"Hola {nombre}, te recordamos tu turno del {fecha} a las {hora} en {sede}. Respondé SI para confirmar tu asistencia. Gracias.";

      var mensaje = new WhatsAppMensaje
      {
        Telefono = notificacion.Telefono,
        Texto = texto,
        UsaPlantilla = !string.IsNullOrWhiteSpace(notificacion.Plantilla),
        Plantilla = notificacion.Plantilla,
        // Variables del cuerpo de la plantilla, en orden:
        //   {{1}} nombre · {{2}} fecha · {{3}} hora · {{4}} sede
        Variables = new List<WhatsAppVariable>
        {
          new WhatsAppVariable("nombre", nombre),
          new WhatsAppVariable("fecha", fecha),
          new WhatsAppVariable("hora", hora),
          new WhatsAppVariable("sede", sede),
        },
        // El mismo teléfono en los formatos que Meta reconoce. Sólo se
        // usan si el primero es rechazado por la lista de destinatarios
        // de prueba (#131030): Meta guarda los móviles argentinos como
        // 54 + área + 15 + local, no con el 9.
        VariantesTelefono = TelefonoNormalizer.Variantes(notificacion.Telefono).ToList(),
      };

      // Lo que queda guardado es lo que se mandó (así el front muestra
      // exactamente lo que el paciente recibió).
      notificacion.Mensaje = texto;

      // Con plantilla: el recordatorio lleva los botones para que el
      // paciente confirme sin escribir. Sólo si el provider los habilita
      // (no todas las cuentas de Meta pueden usar botones con payload, y
      // la plantilla tiene que tenerlos).
      if (mensaje.UsaPlantilla && _whatsAppSender.EnviarBotones)
        mensaje.Botones = BotonesConfirmacion;

      notificacion.Intentos += 1;

      try
      {
        var resultado = _whatsAppSender.EnviarAsync(mensaje).GetAwaiter().GetResult();

        if (resultado.PendienteAprobacion)
        {
          // La plantilla de Meta todavía no está aprobada: el aviso no se
          // pierde, queda encolado y el worker lo reintenta en unos minutos.
          notificacion.Estado = ESTADO_PENDIENTE;
          notificacion.UltimoError = resultado.Error;
          notificacion.FechaProgramada = DateTime.Now.AddMinutes(REINTENTO_MINUTOS);
          _logger.LogWarning(
            "WhatsApp: no se pudo enviar el aviso {Id} porque la plantilla aún no está aprobada. Se reintenta en {Minutos} minutos.",
            notificacion.Id, REINTENTO_MINUTOS);
          return;
        }

        if (resultado.Exitoso)
        {
          notificacion.Estado = ESTADO_ENVIADO;
          notificacion.FechaEnvio = DateTime.Now;
          notificacion.MessageId = resultado.MessageId;
          notificacion.UltimoError = null;
          _logger.LogInformation(
            "WhatsApp enviado a {Telefono} (notificación {Id}, intento {Intentos}).",
            notificacion.Telefono, notificacion.Id, notificacion.Intentos);
        }
        else
        {
          notificacion.Estado = ESTADO_ERROR;
          notificacion.UltimoError = resultado.Error;
          _logger.LogWarning(
            "Falló el envío de WhatsApp a {Telefono} (notificación {Id}): {Error}",
            notificacion.Telefono, notificacion.Id, resultado.Error);
        }
      }
      catch (Exception ex)
      {
        notificacion.Estado = ESTADO_ERROR;
        notificacion.UltimoError = ex.Message;
        _logger.LogError(ex, "Error inesperado enviando WhatsApp a {Telefono}", notificacion.Telefono);
      }
    }

    /// <summary>
    /// Normaliza un celular al formato E.164 que exige WhatsApp.
    /// Argentina: "11 3333-4444" → 5491133334444.
    /// La implementación vive en <see cref="TelefonoNormalizer"/> porque la
    /// usan también el repositorio de pacientes y el webhook.
    /// </summary>
    public static string NormalizarWhatsApp(string? crudo) =>
      TelefonoNormalizer.NormalizarWhatsApp(crudo);

    // ── Respuestas del paciente (webhook) ───────────────────────────

    /// <summary>
    /// Interpreta lo que respondió el paciente (texto escrito o botón
    /// apretado), actualiza el turno y arma la respuesta.
    ///
    /// Acepta las dos formas:
    ///   · botón → el <paramref name="botonId"/> ("confirmar" / "reagendar");
    ///   · texto → "SI", "SÍ", "CONFIRMO", "NO", "REAGENDAR", etc.
    /// </summary>
    public WhatsAppRespuestaResult ProcesarRespuestaDelPaciente(string telefono, string? texto, string? botonId)
    {
      var normalized = NormalizarWhatsApp(telefono);
      if (string.IsNullOrEmpty(normalized))
        return WhatsAppRespuestaResult.Desconocido("Número de teléfono inválido.");

      // El paciente puede tener el celular en cualquier formato y Meta
      // manda el número en el formato legado (54 + área + 15 + local):
      // comparamos el número local de los dos lados.
      var local = TelefonoNormalizer.Local(normalized);
      var paciente = _unitOfWork.PacienteRepository.GetByCelular(local);
      if (paciente == null)
      {
        _logger.LogWarning("WhatsApp: mensaje de {Telefono} sin paciente asociado.", normalized);
        return WhatsAppRespuestaResult.Desconocido("No se encontró al paciente.");
      }

      var intencion = DetectarIntencion(texto, botonId);
      if (intencion == Intencion.Desconocida)
      {
        return WhatsAppRespuestaResult.Desconocido("Respuesta no reconocida.");
      }

      // El turno pendiente más próximo del paciente (a partir de ahora).
      var turno = _unitOfWork.TurnoRepository.GetProximoPendiente(paciente.Id, DateTime.Now);
      if (turno == null)
      {
        return WhatsAppRespuestaResult.SinTurno(
          "No encontré un turno pendiente tuyo. ¿Me lo confirmás por WhatsApp?");
      }

      var estadoNombre = intencion == Intencion.Confirmar ? "Confirmado" : "Cancelado";
      var estado = _unitOfWork.EstadoTurnoRepository.GetByNombre(estadoNombre);
      if (estado == null)
      {
        _logger.LogError("No se encontró el estado '{Estado}'.", estadoNombre);
        return WhatsAppRespuestaResult.Desconocido($"Falta el estado {estadoNombre}.");
      }

      turno.EstadoTurnoId = estado.Id;
      _unitOfWork.TurnoRepository.Upsert(turno);

      // Queda registrado en el aviso que le mandamos (traza de la respuesta).
      // Se marca el último aviso aunque el envío haya fallado: lo que
      // importa es que el paciente respondió.
      var notificacion = _unitOfWork.NotificacionTurnoRepository
        .GetByTurnoId(turno.Id)
        .FirstOrDefault();
      if (notificacion != null)
      {
        notificacion.RespuestaPaciente = botonId ?? texto;
        notificacion.ConfirmadoEn = DateTime.Now;
      }

      _unitOfWork.Save();

      var fecha = turno.HoraInicio.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
      var hora = turno.HoraInicio.ToString("HH:mm", CultureInfo.InvariantCulture);
      var nombre = paciente.Nombre ?? "";

      var mensaje = intencion == Intencion.Confirmar
        ? $"¡Listo {nombre}! Tu turno del {fecha} a las {hora} quedó confirmado. ¡Te esperamos!"
        : $"Anotado {nombre}. Cancelé tu turno del {fecha} a las {hora}. Cuando quieras agendar uno nuevo, escribinos por acá.";

      _logger.LogInformation(
        "WhatsApp: {Telefono} {Accion} el turno {TurnoId}.",
        normalized, intencion == Intencion.Confirmar ? "confirmó" : "canceló", turno.Id);

      return WhatsAppRespuestaResult.Ok(turno.Id, mensaje);
    }

    /// <summary>Le manda un texto libre al paciente.</summary>
    public async Task EnviarRespuestaAsync(string telefono, string texto)
    {
      var normalized = NormalizarWhatsApp(telefono);
      if (string.IsNullOrEmpty(normalized)) return;

      var resultado = await _whatsAppSender.EnviarAsync(new WhatsAppMensaje
      {
        Telefono = normalized,
        Texto = texto,
        UsaPlantilla = false, // texto libre: We're inside the 24h window.
      });

      if (!resultado.Exitoso)
        _logger.LogWarning("No se pudo responder a {Telefono}: {Error}", normalized, resultado.Error);
    }

    private enum Intencion { Confirmar, Cancelar, Desconocida }

    /// <summary>
    /// Traduce la respuesta del paciente a una intención. Soporta el botón
    /// (que manda un id) y el texto libre ("SI", "confirmo", "no puedo"...).
    /// </summary>
    private static Intencion DetectarIntencion(string? texto, string? botonId)
    {
      if (!string.IsNullOrWhiteSpace(botonId))
      {
        var id = botonId.Trim().ToLowerInvariant();
        if (id.Contains("confirm")) return Intencion.Confirmar;
        if (id.Contains("reagend") || id.Contains("cancel") || id.Contains("no")) return Intencion.Cancelar;
      }

      if (string.IsNullOrWhiteSpace(texto)) return Intencion.Desconocida;

      var t = texto
        .Trim()
        .ToLowerInvariant()
        .TrimEnd('!', '.', '?')
        .Trim();

      if (t is "si" or "sí" or "s" or "ok" or "oka" or "dale" or "confirmo" or "confirmar"
        or "confirmado" or "de acuerdo" or "y" or "1" or "va")
        return Intencion.Confirmar;

      if (t is "no" or "nop" or "n" or "reagendar" or "reagenda" or "no puedo" or "no puedo"
        or "cancelar" or "cancelalo" or "2")
        return Intencion.Cancelar;

      return Intencion.Desconocida;
    }
  }
}
