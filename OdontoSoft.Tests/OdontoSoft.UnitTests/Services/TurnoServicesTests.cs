using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OdontoSoft.Application.Abstractions;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Domain.Models;
using OdontoSoft.Contracts.Dtos;
using OdontoSoft.Application.Services;
using Xunit;

namespace OdontoSoft.UnitTests.Services;

/// <summary>
/// Tests de TurnoServices. Cubre la validación de conflicto de horario
/// (regla que antes vivía en TurnoController.Create, ahora en el service).
/// </summary>
public class TurnoServicesTests
{
  private static TurnoServices CreateService(out Mock<ITurnoRepository> turnoRepoMock)
  {
    return CreateService(out turnoRepoMock, out _);
  }

  private static TurnoServices CreateService(
    out Mock<ITurnoRepository> turnoRepoMock,
    out Mock<INotificacionTurnoServices> notificacionMock)
  {
    var uowMock = new Mock<IUnitOfWork>();
    turnoRepoMock = new Mock<ITurnoRepository>();
    notificacionMock = new Mock<INotificacionTurnoServices>();
    uowMock.Setup(u => u.TurnoRepository).Returns(turnoRepoMock.Object);
    return new TurnoServices(
        NullLogger<TurnoServices>.Instance,
        uowMock.Object,
        new Mock<ICurrentUser>().Object,
        notificacionMock.Object);
  }

  [Fact]
  public void ValidarConflictoHorario_SinConflicto_RetornaOk()
  {
    var service = CreateService(out var turnoRepo);
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    turnoRepo.Setup(r => r.GetByProfesionalByHoraInicio(1, hora)).Returns((Turno?)null);

    var result = service.ValidarConflictoHorario(1, hora);

    result.IsSuccess.Should().BeTrue();
    result.Error.Should().BeNull();
  }

  [Fact]
  public void ValidarConflictoHorario_ConConflicto_RetornaFail()
  {
    var service = CreateService(out var turnoRepo);
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    turnoRepo.Setup(r => r.GetByProfesionalByHoraInicio(1, hora))
        .Returns(new Turno { Id = 5, ProfesionalId = 1, HoraInicio = hora });

    var result = service.ValidarConflictoHorario(1, hora);

    result.IsSuccess.Should().BeFalse();
    result.Error.Should().Contain("ya tiene un turno");
    result.FieldErrors.Should().ContainKey("HoraInicio");
  }

  [Fact]
  public void ValidarConflictoHorario_ConflictoEsElMismoTurno_RetornaOk()
  {
    var service = CreateService(out var turnoRepo);
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    var mismoTurno = new Turno { Id = 5, ProfesionalId = 1, HoraInicio = hora };
    turnoRepo.Setup(r => r.GetByProfesionalByHoraInicio(1, hora)).Returns(mismoTurno);

    // excludeTurnoId = 5 debe ignorar el conflicto consigo mismo
    var result = service.ValidarConflictoHorario(1, hora, excludeTurnoId: 5);

    result.IsSuccess.Should().BeTrue();
  }

  [Fact]
  public void Create_ConConflictoDeHorario_Falla()
  {
    var service = CreateService(out var turnoRepo);
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    turnoRepo.Setup(r => r.GetByProfesionalByHoraInicio(1, hora))
        .Returns(new Turno { Id = 5, ProfesionalId = 1, HoraInicio = hora });

    var result = service.Create(new TurnoDto
    {
      PacienteId = 1,
      ProfesionalId = 1,
      Fecha = hora,
      HoraInicio = hora,
    });

    result.IsSuccess.Should().BeFalse();
  }

  [Fact]
  public void Create_EsSobreturno_NoBloqueaElConflictoDeHorario()
  {
    var service = CreateService(out var turnoRepo);
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    // El profesional ya tiene un turno a esa hora...
    turnoRepo.Setup(r => r.GetByProfesionalByHoraInicio(1, hora))
        .Returns(new Turno { Id = 5, ProfesionalId = 1, HoraInicio = hora });

    // ...pero como es sobreturno, el alta debe permitirse.
    var result = service.Create(new TurnoDto
    {
      PacienteId = 1,
      ProfesionalId = 1,
      Fecha = hora,
      HoraInicio = hora,
      EsSobreturno = true,
    });

    result.IsSuccess.Should().BeTrue();
  }

  [Fact]
  public void Create_ConRecordatorioWhatsApp_ProgramaLaNotificacion()
  {
    var service = CreateService(out var turnoRepo, out var notificacion);
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    turnoRepo.Setup(r => r.GetByProfesionalByHoraInicio(1, hora)).Returns((Turno?)null);

    service.Create(new TurnoDto
    {
      PacienteId = 1,
      ProfesionalId = 1,
      Fecha = hora,
      HoraInicio = hora,
      EnviarRecordatorioWhatsApp = true,
    });

    notificacion.Verify(n => n.ProgramarRecordatorio(It.IsAny<Turno>()), Times.Once);
  }

  [Fact]
  public void Create_SinRecordatorioWhatsApp_NoProgramaLaNotificacion()
  {
    var service = CreateService(out var turnoRepo, out var notificacion);
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    turnoRepo.Setup(r => r.GetByProfesionalByHoraInicio(1, hora)).Returns((Turno?)null);

    service.Create(new TurnoDto
    {
      PacienteId = 1,
      ProfesionalId = 1,
      Fecha = hora,
      HoraInicio = hora,
    });

    notificacion.Verify(n => n.ProgramarRecordatorio(It.IsAny<Turno>()), Times.Never);
  }
}
