using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OdontoSoft.Application.Abstractions;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Application.Services;
using OdontoSoft.Domain.Models;
using OdontoSoft.Infrastructure.Notifications;
using System;
using Xunit;

namespace OdontoSoft.UnitTests.Services;

/// <summary>
/// Tests de la confirmación del turno por WhatsApp: el paciente responde
/// (texto o botón) y el turno pasa a "Confirmado".
/// </summary>
public class WhatsAppConfirmacionTests
{
  private static NotificacionTurnoServices CreateService(
    out Mock<IUnitOfWork> uow,
    out Mock<IPacienteRepository> pacientes,
    out Mock<ITurnoRepository> turnos,
    out Mock<IEstadoTurnoRepository> estados)
  {
    uow = new Mock<IUnitOfWork>();
    pacientes = new Mock<IPacienteRepository>();
    turnos = new Mock<ITurnoRepository>();
    estados = new Mock<IEstadoTurnoRepository>();
    var notificaciones = new Mock<INotificacionTurnoRepository>();
    var sender = new Mock<IWhatsAppSender>();

    uow.Setup(u => u.PacienteRepository).Returns(pacientes.Object);
    uow.Setup(u => u.TurnoRepository).Returns(turnos.Object);
    uow.Setup(u => u.EstadoTurnoRepository).Returns(estados.Object);
    uow.Setup(u => u.NotificacionTurnoRepository).Returns(notificaciones.Object);
    notificaciones.Setup(n => n.GetByTurnoId(It.IsAny<int>()))
        .Returns(new List<NotificacionTurno>().AsQueryable());

    return new NotificacionTurnoServices(
      NullLogger<NotificacionTurnoServices>.Instance,
      uow.Object,
      new Mock<ICurrentUser>().Object,
      sender.Object);
  }

  private static void Preparar(
    Mock<IPacienteRepository> pacientes,
    Mock<ITurnoRepository> turnos,
    Mock<IEstadoTurnoRepository> estados)
  {
    pacientes.Setup(p => p.GetByCelular(It.IsAny<string>()))
        .Returns(new Paciente { Id = 2, Nombre = "Mauro", Apellido = "Perelda", Celular = "3534256739" });

    turnos.Setup(t => t.GetProximoPendiente(2, It.IsAny<DateTime>()))
        .Returns(new Turno { Id = 7, PacienteId = 2, HoraInicio = DateTime.Now.AddDays(2) });

    estados.Setup(e => e.GetByNombre("Confirmado"))
        .Returns(new EstadoTurno { Id = 2, Nombre = "Confirmado" });
    estados.Setup(e => e.GetByNombre("Cancelado"))
        .Returns(new EstadoTurno { Id = 3, Nombre = "Cancelado" });
  }

  [Fact]
  public void ProcesarRespuesta_BotonConfirmar_ConfirmaElTurno()
  {
    var service = CreateService(out _, out var pacientes, out var turnos, out var estados);
    Preparar(pacientes, turnos, estados);

    var resultado = service.ProcesarRespuestaDelPaciente("5493534256739", null, "confirmar");

    resultado.Atendido.Should().BeTrue();
    resultado.TurnoId.Should().Be(7);
    resultado.Mensaje.Should().Contain("confirmado");

    turnos.Verify(t => t.Upsert(It.Is<Turno>(x => x.Id == 7 && x.EstadoTurnoId == 2)), Times.Once);
  }

  [Theory]
  [InlineData("SI")]
  [InlineData("sí")]
  [InlineData("confirmo")]
  [InlineData("Confirmado")]
  [InlineData("dale")]
  [InlineData("1")]
  public void ProcesarRespuesta_TextoDeConfirmacion_ConfirmaElTurno(string texto)
  {
    var service = CreateService(out _, out var pacientes, out var turnos, out var estados);
    Preparar(pacientes, turnos, estados);

    var resultado = service.ProcesarRespuestaDelPaciente("5493534256739", texto, null);

    resultado.Atendido.Should().BeTrue();
    turnos.Verify(t => t.Upsert(It.Is<Turno>(x => x.EstadoTurnoId == 2)), Times.Once);
  }

  [Theory]
  [InlineData("NO")]
  [InlineData("no puedo")]
  [InlineData("reagendar")]
  public void ProcesarRespuesta_TextoDeReagendar_CancelaElTurno(string texto)
  {
    var service = CreateService(out _, out var pacientes, out var turnos, out var estados);
    Preparar(pacientes, turnos, estados);

    var resultado = service.ProcesarRespuestaDelPaciente("5493534256739", texto, null);

    resultado.Atendido.Should().BeTrue();
    turnos.Verify(t => t.Upsert(It.Is<Turno>(x => x.EstadoTurnoId == 3)), Times.Once);
  }

  [Fact]
  public void ProcesarRespuesta_BotonReagendar_CancelaElTurno()
  {
    var service = CreateService(out _, out var pacientes, out var turnos, out var estados);
    Preparar(pacientes, turnos, estados);

    var resultado = service.ProcesarRespuestaDelPaciente("5493534256739", null, "reagendar");

    resultado.Atendido.Should().BeTrue();
    turnos.Verify(t => t.Upsert(It.Is<Turno>(x => x.EstadoTurnoId == 3)), Times.Once);
  }

  [Fact]
  public void ProcesarRespuesta_Desconocido_NoTocaElTurno()
  {
    var service = CreateService(out _, out var pacientes, out var turnos, out var estados);
    Preparar(pacientes, turnos, estados);

    var resultado = service.ProcesarRespuestaDelPaciente("5493534256739", "hola qué tal", null);

    resultado.Atendido.Should().BeFalse();
    turnos.Verify(t => t.Upsert(It.IsAny<Turno>()), Times.Never);
  }

  [Fact]
  public void ProcesarRespuesta_SinPaciente_NoTocaElTurno()
  {
    var service = CreateService(out _, out var pacientes, out var turnos, out var estados);
    Preparar(pacientes, turnos, estados);
    pacientes.Setup(p => p.GetByCelular(It.IsAny<string>())).Returns((Paciente?)null);

    var resultado = service.ProcesarRespuestaDelPaciente("5499999999999", "SI", null);

    resultado.Atendido.Should().BeFalse();
    turnos.Verify(t => t.Upsert(It.IsAny<Turno>()), Times.Never);
  }

  [Fact]
  public void ProcesarRespuesta_SinTurnoPendiente_AvisaQueNoHayTurno()
  {
    var service = CreateService(out _, out var pacientes, out var turnos, out var estados);
    Preparar(pacientes, turnos, estados);
    turnos.Setup(t => t.GetProximoPendiente(2, It.IsAny<DateTime>())).Returns((Turno?)null);

    var resultado = service.ProcesarRespuestaDelPaciente("5493534256739", "SI", null);

    resultado.Atendido.Should().BeFalse();
    resultado.Mensaje.Should().NotBeNullOrWhiteSpace();
  }
}

/// <summary>
/// Tests de la firma del webhook: sin ella, cualquiera podría confirmar
/// turnos a nombre de un paciente.
/// </summary>
public class WhatsAppSignatureTests
{
  [Fact]
  public void EsValida_ConLaFirmaCorrecta_True()
  {
    const string secreto = "app-secret-de-prueba";
    const string cuerpo = "{\"object\":\"whatsapp_business_account\"}";
    var firma = "sha256=" + WhatsAppSignatureValidator.Calcular(cuerpo, secreto);

    WhatsAppSignatureValidator.EsValida(firma, cuerpo, secreto).Should().BeTrue();
  }

  [Fact]
  public void EsValida_ConElCuerpoModificado_False()
  {
    const string secreto = "app-secret-de-prueba";
    const string cuerpo = "{\"object\":\"whatsapp_business_account\"}";
    var firma = "sha256=" + WhatsAppSignatureValidator.Calcular(cuerpo, secreto);

    WhatsAppSignatureValidator.EsValida(firma, cuerpo + " adulterado", secreto).Should().BeFalse();
  }

  [Fact]
  public void EsValida_SinAppSecret_False()
  {
    WhatsAppSignatureValidator.EsValida("sha256=abc", "{}", null).Should().BeFalse();
    WhatsAppSignatureValidator.EsValida("sha256=abc", "{}", "").Should().BeFalse();
  }

  [Fact]
  public void EsValida_SinFirma_False()
  {
    WhatsAppSignatureValidator.EsValida(null, "{}", "secreto").Should().BeFalse();
  }
}
