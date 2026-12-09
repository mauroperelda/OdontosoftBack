using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OdontoSoft.Application.Abstractions;
using OdontoSoft.Application.Abstractions.Persistence;
using System.Collections.Generic;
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
    return CreateService(out turnoRepoMock, out notificacionMock, null, null);
  }

  private static TurnoServices CreateService(
    out Mock<ITurnoRepository> turnoRepoMock,
    out Mock<INotificacionTurnoServices> notificacionMock,
    ICurrentUser? currentUser = null,
    Mock<IProfesionalRepository>? profesionalRepoMock = null)
  {
    var uowMock = new Mock<IUnitOfWork>();
    turnoRepoMock = new Mock<ITurnoRepository>();
    notificacionMock = new Mock<INotificacionTurnoServices>();

    // El estado por defecto de un turno nuevo es "Pendiente".
    var estadoRepoMock = new Mock<IEstadoTurnoRepository>();
    estadoRepoMock.Setup(r => r.GetByNombre("Pendiente"))
        .Returns(new EstadoTurno { Id = 1, Nombre = "Pendiente" });

    var profRepoMock = profesionalRepoMock ?? new Mock<IProfesionalRepository>();

    uowMock.Setup(u => u.TurnoRepository).Returns(turnoRepoMock.Object);
    uowMock.Setup(u => u.EstadoTurnoRepository).Returns(estadoRepoMock.Object);
    uowMock.Setup(u => u.ProfesionalRepository).Returns(profRepoMock.Object);
    return new TurnoServices(
        NullLogger<TurnoServices>.Instance,
        uowMock.Object,
        currentUser ?? new Mock<ICurrentUser>().Object,
        notificacionMock.Object);
  }

  [Fact]
  public void ValidarConflictoHorario_SinConflicto_RetornaOk()
  {
    var service = CreateService(out var turnoRepo);
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    turnoRepo.Setup(r => r.GetByProfesionalEnFecha(1, hora.Date)).Returns(new List<Turno>());

    var result = service.ValidarConflictoHorario(1, hora);

    result.IsSuccess.Should().BeTrue();
    result.Error.Should().BeNull();
  }

  [Fact]
  public void ValidarConflictoHorario_ConConflicto_RetornaFail()
  {
    var service = CreateService(out var turnoRepo);
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    turnoRepo.Setup(r => r.GetByProfesionalEnFecha(1, hora.Date))
        .Returns(new List<Turno> { new Turno { Id = 5, ProfesionalId = 1, HoraInicio = hora } });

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
    turnoRepo.Setup(r => r.GetByProfesionalEnFecha(1, hora.Date))
        .Returns(new List<Turno> { mismoTurno });

    // excludeTurnoId = 5 debe ignorar el conflicto consigo mismo
    var result = service.ValidarConflictoHorario(1, hora, excludeTurnoId: 5);

    result.IsSuccess.Should().BeTrue();
  }

  [Fact]
  public void Create_ConConflictoDeHorario_Falla()
  {
    var service = CreateService(out var turnoRepo);
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    turnoRepo.Setup(r => r.GetByProfesionalEnFecha(1, hora.Date))
        .Returns(new List<Turno> { new Turno { Id = 5, ProfesionalId = 1, HoraInicio = hora } });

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
  public void ValidarConflictoHorario_TurnoQueSePisaPeroNoEmpiezaALaMismaHora_RetornaFail()
  {
    var service = CreateService(out var turnoRepo);
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    // El profesional tiene un turno de 09:30 a 10:30: el nuevo (10:00 a
    // 10:45) lo pisa, aunque no empiece a la misma hora.
    turnoRepo.Setup(r => r.GetByProfesionalEnFecha(1, hora.Date))
        .Returns(new List<Turno>
        {
          new Turno
          {
            Id = 5,
            ProfesionalId = 1,
            HoraInicio = new DateTime(2026, 10, 16, 9, 30, 0),
            HoraFin = new DateTime(2026, 10, 16, 10, 30, 0),
          }
        });

    var result = service.ValidarConflictoHorario(1, hora, hora.AddMinutes(45));

    result.IsSuccess.Should().BeFalse();
    result.Error.Should().Contain("09:30");
  }

  [Fact]
  public void ValidarConflictoHorario_TurnoQueTerminaJustoAntes_RetornaOk()
  {
    var service = CreateService(out var turnoRepo);
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    // El turno anterior termina a las 10:00: no hay conflicto.
    turnoRepo.Setup(r => r.GetByProfesionalEnFecha(1, hora.Date))
        .Returns(new List<Turno>
        {
          new Turno
          {
            Id = 5,
            ProfesionalId = 1,
            HoraInicio = new DateTime(2026, 10, 16, 9, 0, 0),
            HoraFin = new DateTime(2026, 10, 16, 10, 0, 0),
          }
        });

    var result = service.ValidarConflictoHorario(1, hora, hora.AddMinutes(30));

    result.IsSuccess.Should().BeTrue();
  }

  [Fact]
  public void Create_EsSobreturno_NoBloqueaElConflictoDeHorario()
  {
    var service = CreateService(out var turnoRepo);
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    // El profesional ya tiene un turno a esa hora...
    turnoRepo.Setup(r => r.GetByProfesionalEnFecha(1, hora.Date))
        .Returns(new List<Turno> { new Turno { Id = 5, ProfesionalId = 1, HoraInicio = hora } });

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
    turnoRepo.Setup(r => r.GetByProfesionalEnFecha(1, hora.Date)).Returns(new List<Turno>());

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
    turnoRepo.Setup(r => r.GetByProfesionalEnFecha(1, hora.Date)).Returns(new List<Turno>());

    service.Create(new TurnoDto
    {
      PacienteId = 1,
      ProfesionalId = 1,
      Fecha = hora,
      HoraInicio = hora,
    });

    notificacion.Verify(n => n.ProgramarRecordatorio(It.IsAny<Turno>()), Times.Never);
  }

  // ── Regla de roles: quién puede elegir el profesional del turno ────────

  /// <summary>Usuario con el rol "profesional" (agenda para sí mismo).</summary>
  private static Mock<ICurrentUser> UsuarioProfesional(int usuarioId)
  {
    var mock = new Mock<ICurrentUser>();
    mock.Setup(c => c.Id).Returns(usuarioId);
    mock.Setup(c => c.HasRole(RoleCodes.PROFESIONAL)).Returns(true);
    mock.Setup(c => c.HasRole(RoleCodes.ADMIN)).Returns(false);
    mock.Setup(c => c.HasRole(RoleCodes.RECEPCIONISTA)).Returns(false);
    return mock;
  }

  /// <summary>Usuario con el rol "admin" (puede elegir cualquier profesional).</summary>
  private static Mock<ICurrentUser> UsuarioAdmin()
  {
    var mock = new Mock<ICurrentUser>();
    mock.Setup(c => c.Id).Returns(1);
    mock.Setup(c => c.HasRole(RoleCodes.ADMIN)).Returns(true);
    return mock;
  }

  private static Mock<IProfesionalRepository> ProfesionalDelUsuario(int usuarioId, int profesionalId)
  {
    var mock = new Mock<IProfesionalRepository>();
    mock.Setup(r => r.GetByUsuarioId(usuarioId))
        .Returns(new Profesional { Id = profesionalId, Nombre = "Leonel", Apellido = "Virhuez" });
    return mock;
  }

  [Fact]
  public void Create_UsuarioProfesional_FuerzaElProfesionalPropio()
  {
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    var service = CreateService(
        out var turnoRepo,
        out _,
        UsuarioProfesional(usuarioId: 2).Object,
        ProfesionalDelUsuario(usuarioId: 2, profesionalId: 7));
    turnoRepo.Setup(r => r.GetByProfesionalEnFecha(It.IsAny<int>(), It.IsAny<DateTime>()))
        .Returns(new List<Turno>());

    // El request pide otro profesional (3), pero el usuario es el profesional 7.
    var vm = new TurnoDto
    {
      PacienteId = 1,
      ProfesionalId = 3,
      Fecha = hora,
      HoraInicio = hora,
    };

    var result = service.Create(vm);

    result.IsSuccess.Should().BeTrue();
    vm.ProfesionalId.Should().Be(7, "un profesional agenda para sí mismo.");
  }

  [Fact]
  public void Create_UsuarioAdmin_MantieneElProfesionalElegido()
  {
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    var service = CreateService(
        out var turnoRepo,
        out _,
        UsuarioAdmin().Object,
        ProfesionalDelUsuario(usuarioId: 1, profesionalId: 7));
    turnoRepo.Setup(r => r.GetByProfesionalEnFecha(It.IsAny<int>(), It.IsAny<DateTime>()))
        .Returns(new List<Turno>());

    var vm = new TurnoDto
    {
      PacienteId = 1,
      ProfesionalId = 3,
      Fecha = hora,
      HoraInicio = hora,
    };

    var result = service.Create(vm);

    result.IsSuccess.Should().BeTrue();
    vm.ProfesionalId.Should().Be(3, "el administrador sí puede elegir el profesional.");
  }

  [Fact]
  public void Update_UsuarioProfesional_TurnoDeOtroProfesional_Falla()
  {
    var hora = new DateTime(2026, 10, 16, 10, 0, 0);
    var service = CreateService(
        out var turnoRepo,
        out _,
        UsuarioProfesional(usuarioId: 2).Object,
        ProfesionalDelUsuario(usuarioId: 2, profesionalId: 7));

    // El turno es del profesional 9, no del 7 (el del usuario).
    turnoRepo.Setup(r => r.GetByTurnoId(5)).Returns(new Turno
    {
      Id = 5,
      ProfesionalId = 9,
      Fecha = hora,
      HoraInicio = hora,
    });

    var result = service.Update(5, new TurnoDto
    {
      PacienteId = 1,
      ProfesionalId = 7,
      Fecha = hora,
      HoraInicio = hora,
    });

    result.IsSuccess.Should().BeFalse();
    result.Error.Should().Contain("tus propios turnos");
  }
}
