using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OdontoSoft.Application.Abstractions;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Application.Common;
using OdontoSoft.Application.Services;
using OdontoSoft.Domain.Models;
using System;
using Xunit;

namespace OdontoSoft.UnitTests.Services;

/// <summary>
/// Tests de la outbox de notificaciones de WhatsApp.
/// Lo más importante es el normalizador de teléfonos: WhatsApp exige E.164
/// y los celulares se cargan de todas las formas posibles.
/// </summary>
public class NotificacionTurnoServicesTests
{
  private static NotificacionTurnoServices CreateService(
    out Mock<IUnitOfWork> uowMock,
    out Mock<INotificacionTurnoRepository> repoMock,
    out Mock<IWhatsAppSender> senderMock)
  {
    uowMock = new Mock<IUnitOfWork>();
    repoMock = new Mock<INotificacionTurnoRepository>();
    var pacienteRepo = new Mock<IPacienteRepository>();
    senderMock = new Mock<IWhatsAppSender>();

    uowMock.Setup(u => u.NotificacionTurnoRepository).Returns(repoMock.Object);
    uowMock.Setup(u => u.PacienteRepository).Returns(pacienteRepo.Object);

    return new NotificacionTurnoServices(
      NullLogger<NotificacionTurnoServices>.Instance,
      uowMock.Object,
      new Mock<ICurrentUser>().Object,
      senderMock.Object);
  }

  [Theory]
  [InlineData("11 3333-4444", "5491133334444")]
  [InlineData("11-3333-4444", "5491133334444")]
  [InlineData("(011) 3333-4444", "5491133334444")]
  [InlineData("+54 9 11 3333-4444", "5491133334444")]
  [InlineData("5491133334444", "5491133334444")]
  [InlineData("15 11 3333-4444", "5491133334444")]
  [InlineData("011 15 3333-4444", "5491133334444")]
  [InlineData("0 15 11 3333-4444", "5491133334444")]
  [InlineData("9 11 3333-4444", "5491133334444")]
  public void NormalizarWhatsApp_ConDistintosFormatos_DevuelveElNumeroE164(string entrada, string esperado)
  {
    NotificacionTurnoServices.NormalizarWhatsApp(entrada).Should().Be(esperado);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("sin numeros")]
  public void NormalizarWhatsApp_SinTelefono_DevuelveVacio(string? entrada)
  {
    NotificacionTurnoServices.NormalizarWhatsApp(entrada).Should().BeEmpty();
  }

  [Theory]
  // El número local es la clave con la que se empareja el WhatsApp entrante
  // con el celular cargado: los dos lados pueden tener formatos distintos.
  [InlineData("3534 25-6739", "3534256739")]
  [InlineData("0353 15 425-6739", "3534256739")]
  [InlineData("5493534256739", "3534256739")]
  [InlineData("54353154256739", "3534256739")]  // formato legado de Meta
  [InlineData("+54 9 353 425-6739", "3534256739")]
  [InlineData("11 3333-4444", "1133334444")]
  [InlineData("011 15 3333-4444", "1133334444")]
  [InlineData("5491133334444", "1133334444")]
  [InlineData("54111533334444", "1133334444")]  // legado de Meta en CABA
  public void Local_ConDistintosFormatos_DevuelveElNumeroLocal(string entrada, string esperado)
  {
    TelefonoNormalizer.Local(entrada).Should().Be(esperado);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("sin numeros")]
  public void Local_SinTelefono_DevuelveVacio(string? entrada)
  {
    TelefonoNormalizer.Local(entrada).Should().BeEmpty();
  }

  [Fact]
  public void ProgramarRecordatorio_SinCelular_NoProgramaNada()
  {
    var service = CreateService(out var uow, out var repo, out _);
    var pacienteRepo = new Mock<IPacienteRepository>();
    pacienteRepo.Setup(p => p.GetById(1)).Returns(new Paciente { Id = 1, Celular = null });
    uow.Setup(u => u.PacienteRepository).Returns(pacienteRepo.Object);
    repo.Setup(r => r.GetPendientePorTurno(It.IsAny<int>(), It.IsAny<string>())).Returns((NotificacionTurno?)null);

    var resultado = service.ProgramarRecordatorio(new Turno
    {
      Id = 10,
      PacienteId = 1,
      HoraInicio = DateTime.Now.AddDays(2),
      EnviarRecordatorioWhatsApp = true,
    });

    resultado.Should().BeNull();
    repo.Verify(r => r.Add(It.IsAny<NotificacionTurno>()), Times.Never);
  }

  [Fact]
  public void ProgramarRecordatorio_ConCelular_AgendaLaNotificacion24hAntes()
  {
    var service = CreateService(out var uow, out var repo, out var sender);
    sender.Setup(s => s.PlantillaRecordatorio).Returns("recordatorio_turno");
    var pacienteRepo = new Mock<IPacienteRepository>();
    pacienteRepo.Setup(p => p.GetById(1)).Returns(new Paciente { Id = 1, Nombre = "Ana", Apellido = "Pérez", Celular = "11 3333-4444" });
    uow.Setup(u => u.PacienteRepository).Returns(pacienteRepo.Object);
    repo.Setup(r => r.GetPendientePorTurno(It.IsAny<int>(), It.IsAny<string>())).Returns((NotificacionTurno?)null);

    var inicio = DateTime.Now.AddDays(3);
    service.ProgramarRecordatorio(new Turno
    {
      Id = 10,
      PacienteId = 1,
      HoraInicio = inicio,
      EnviarRecordatorioWhatsApp = true,
    });

    repo.Verify(r => r.Add(It.Is<NotificacionTurno>(n =>
      n.Telefono == "5491133334444" &&
      n.Estado == "Pendiente" &&
      n.Tipo == "Recordatorio24h" &&
      // La plantilla viene del proveedor: sin ella Meta rechaza el texto libre.
      n.Plantilla == "recordatorio_turno" &&
      Math.Abs((n.FechaProgramada - inicio.AddHours(-24)).TotalMinutes) < 1)), Times.Once);
  }

  [Fact]
  public void ProgramarRecordatorio_SinPedirRecordatorio_NoProgramaNada()
  {
    var service = CreateService(out _, out var repo, out _);
    repo.Setup(r => r.GetPendientePorTurno(It.IsAny<int>(), It.IsAny<string>())).Returns((NotificacionTurno?)null);

    var resultado = service.ProgramarRecordatorio(new Turno
    {
      Id = 10,
      PacienteId = 1,
      HoraInicio = DateTime.Now.AddDays(2),
      EnviarRecordatorioWhatsApp = false,
    });

    resultado.Should().BeNull();
    repo.Verify(r => r.Add(It.IsAny<NotificacionTurno>()), Times.Never);
  }
}
