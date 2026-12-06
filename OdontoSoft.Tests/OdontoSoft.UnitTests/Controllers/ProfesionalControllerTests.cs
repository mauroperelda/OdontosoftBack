using AutoMapper;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OdontoSoft.API.Controllers;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Contracts.Dtos;
using OdontoSoft.Domain.Models;
using OdontoSoft.Infrastructure.Mapping;
using Xunit;
using IUnitOfWork = OdontoSoft.Application.Abstractions.Persistence.IUnitOfWork;

namespace OdontoSoft.UnitTests.Controllers;

/// <summary>
/// Tests del vínculo entre un usuario de identidad (base `odontosoft_auth`)
/// y la ficha de profesional (base `odontosoft`).
///
/// No hay FK entre las dos bases: el lazo es `profesional.usuario_id`,
/// que apunta al `User.id` de la identidad. Estos tests fijan el
/// comportamiento de los tres endpoints que exponen ese lazo:
///   POST   /api/profesional/DesdeUsuario
///   GET    /api/profesional/by-usuario/{usuarioId}
///   DELETE /api/profesional/by-usuario/{usuarioId}
/// </summary>
public class ProfesionalControllerTests
{
  private static IMapper CreateMapper() =>
    new MapperConfiguration(
      cfg => cfg.AddProfile<ApplicationProfile>(),
      NullLoggerFactory.Instance)
    .CreateMapper();

  private static (ProfesionalController Controller, Mock<IProfesionalRepository> Repo) CreateController()
  {
    var repo = new Mock<IProfesionalRepository>(MockBehavior.Strict);

    var uow = new Mock<IUnitOfWork>();
    uow.SetupGet(x => x.ProfesionalRepository).Returns(repo.Object);
    uow.Setup(x => x.Save()).Returns(1);

    return (new ProfesionalController(uow.Object, CreateMapper()), repo);
  }

  private static ProfesionalDto NuevoDto(int usuarioId) => new()
  {
    Nombre = "Ana",
    Apellido = "Gómez",
    Dni = "22222222",
    Email = "ana@test.com",
    Celular = "3515550000",
    Cuit = "27-22222222-3",
    UsuarioId = usuarioId,
  };

  [Fact]
  public void DesdeUsuario_CreaProfesional_CuandoElUsuarioNoTeniaFicha()
  {
    var (controller, repo) = CreateController();
    repo.Setup(r => r.GetByUsuarioId(7)).Returns((Profesional?)null);
    repo.Setup(r => r.Add(It.IsAny<Profesional>()))
      .Callback<Profesional>(p => p.Id = 42)
      .Returns(true);

    var result = controller.DesdeUsuario(NuevoDto(7));

    repo.Verify(r => r.Add(It.Is<Profesional>(p =>
      p.UsuarioId == 7 &&
      p.Nombre == "Ana" &&
      p.Apellido == "Gómez" &&
      p.Dni == "22222222")), Times.Once);
    repo.Verify(r => r.Upsert(It.IsAny<Profesional>()), Times.Never);

    var created = result.Result.Should().BeOfType<CreatedAtActionResult>().Subject;
    var dto = created.Value.Should().BeOfType<ProfesionalDto>().Subject;
    dto.UsuarioId.Should().Be(7);
    dto.Id.Should().Be(42);
  }

  [Fact]
  public void DesdeUsuario_ActualizaElProfesionalExistente_NoDuplica()
  {
    var (controller, repo) = CreateController();

    var existente = new Profesional
    {
      Id = 10,
      Nombre = "Nombre viejo",
      Apellido = "Apellido viejo",
      Dni = "22222222",
      UsuarioId = 7,
    };
    repo.Setup(r => r.GetByUsuarioId(7)).Returns(existente);
    repo.Setup(r => r.Upsert(It.IsAny<Profesional>())).Returns(true);

    var dto = NuevoDto(7);
    dto.Nombre = "Ana María";

    controller.DesdeUsuario(dto);

    // No se agrega una fila nueva: se actualiza la existente.
    repo.Verify(r => r.Add(It.IsAny<Profesional>()), Times.Never);
    repo.Verify(r => r.Upsert(It.Is<Profesional>(p => p.Id == 10)), Times.Once);

    existente.Nombre.Should().Be("Ana María");
    existente.UsuarioId.Should().Be(7, "el vínculo con el usuario no se pierde al actualizar.");
  }

  [Fact]
  public void DesdeUsuario_SinUsuarioId_DevuelveBadRequest()
  {
    var (controller, repo) = CreateController();

    var dto = NuevoDto(7);
    dto.UsuarioId = null;

    var result = controller.DesdeUsuario(dto);

    result.Result.Should().BeOfType<BadRequestObjectResult>();
    repo.Verify(r => r.Add(It.IsAny<Profesional>()), Times.Never);
    repo.Verify(r => r.Upsert(It.IsAny<Profesional>()), Times.Never);
  }

  [Fact]
  public void DesdeUsuario_PreservaLosDatosQueNoEstanEnElFormDeUsuario()
  {
    var (controller, repo) = CreateController();

    var existente = new Profesional
    {
      Id = 10,
      Nombre = "Ana",
      Apellido = "Gómez",
      Dni = "22222222",
      UsuarioId = 7,
      Domicilio = "Av. Rivadavia 5000",
      ProvinciaId = 3,
      LocalidadId = 9,
      FechaNacimiento = new DateTime(1985, 4, 1),
    };
    repo.Setup(r => r.GetByUsuarioId(7)).Returns(existente);
    repo.Setup(r => r.Upsert(It.IsAny<Profesional>())).Returns(true);

    // El body del form de usuario no trae domicilio ni localité.
    controller.DesdeUsuario(NuevoDto(7));

    existente.Domicilio.Should().Be("Av. Rivadavia 5000");
    existente.ProvinciaId.Should().Be(3);
    existente.LocalidadId.Should().Be(9);
    existente.FechaNacimiento.Should().Be(new DateTime(1985, 4, 1));
  }

  [Fact]
  public void GetByUsuarioId_DevuelveElProfesionalDelUsuario()
  {
    var (controller, repo) = CreateController();
    repo.Setup(r => r.GetByUsuarioId(7)).Returns(new Profesional
    {
      Id = 10,
      Nombre = "Ana",
      Apellido = "Gómez",
      Dni = "22222222",
      UsuarioId = 7,
    });

    var result = controller.GetByUsuarioId(7);

    var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
    var dto = ok.Value.Should().BeOfType<ProfesionalDto>().Subject;
    dto.Id.Should().Be(10);
    dto.UsuarioId.Should().Be(7);
  }

  [Fact]
  public void GetByUsuarioId_SinFicha_DevuelveNotFound()
  {
    var (controller, repo) = CreateController();
    repo.Setup(r => r.GetByUsuarioId(7)).Returns((Profesional?)null);

    var result = controller.GetByUsuarioId(7);

    result.Result.Should().BeOfType<NotFoundObjectResult>();
  }

  [Fact]
  public void DesvincularUsuario_LimpiaElVinculoYNoBorraLaFicha()
  {
    var (controller, repo) = CreateController();

    var existente = new Profesional
    {
      Id = 10,
      Nombre = "Ana",
      Apellido = "Gómez",
      Dni = "22222222",
      UsuarioId = 7,
    };
    repo.Setup(r => r.GetByUsuarioId(7)).Returns(existente);
    repo.Setup(r => r.Upsert(It.IsAny<Profesional>())).Returns(true);

    var result = controller.DesvincularUsuario(7);

    result.Should().BeOfType<NoContentResult>();
    existente.UsuarioId.Should().BeNull();
    repo.Verify(r => r.Delete(It.IsAny<int>()), Times.Never);
  }

  [Fact]
  public void DesvincularUsuario_SinFicha_NoFalla()
  {
    var (controller, repo) = CreateController();
    repo.Setup(r => r.GetByUsuarioId(7)).Returns((Profesional?)null);

    var result = controller.DesvincularUsuario(7);

    result.Should().BeOfType<NoContentResult>();
    repo.Verify(r => r.Upsert(It.IsAny<Profesional>()), Times.Never);
  }

  [Fact]
  public void Update_SinUsuarioIdEnElBody_ConservaElVinculo()
  {
    var (controller, repo) = CreateController();

    var existente = new Profesional
    {
      Id = 10,
      Nombre = "Ana",
      Apellido = "Gómez",
      Dni = "22222222",
      UsuarioId = 7,
    };
    repo.Setup(r => r.GetById(10)).Returns(existente);
    repo.Setup(r => r.Upsert(It.IsAny<Profesional>())).Returns(true);

    var dto = NuevoDto(7);
    dto.UsuarioId = null;
    dto.Nombre = "Ana María";

    controller.Update(10, dto);

    existente.UsuarioId.Should().Be(7,
      "un update sin UsuarioId no debe desvincular el profesional.");
    existente.Nombre.Should().Be("Ana María");
  }

  [Fact]
  public void Create_ConUsuarioIdYaVinculado_DevuelveConflict()
  {
    var (controller, repo) = CreateController();
    repo.Setup(r => r.GetByUsuarioId(7)).Returns(new Profesional { Id = 10, UsuarioId = 7 });

    var result = controller.Create(NuevoDto(7));

    result.Result.Should().BeOfType<ConflictObjectResult>();
    repo.Verify(r => r.Add(It.IsAny<Profesional>()), Times.Never);
  }
}
