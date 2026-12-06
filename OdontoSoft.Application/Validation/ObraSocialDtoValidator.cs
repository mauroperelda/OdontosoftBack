using FluentValidation;
using OdontoSoft.Contracts.Dtos;

namespace OdontoSoft.Application.Validation;

/// <summary>
/// Reglas de validación de <see cref="ObraSocialDto"/> (catálogo de obras
/// sociales). Devuelve 400 con errores field-keyed, el mismo formato que
/// espera el front.
/// </summary>
public class ObraSocialDtoValidator : AbstractValidator<ObraSocialDto>
{
  public ObraSocialDtoValidator()
  {
    RuleFor(x => x.Nombre)
      .NotEmpty().WithMessage("El nombre de la obra social es obligatorio.")
      .MaximumLength(120).WithMessage("El nombre no puede superar los 120 caracteres.");
  }
}
