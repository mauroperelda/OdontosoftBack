using AutoMapper;
using OdontoSoft.Domain.Models;
using OdontoSoft.Contracts.Dtos;
using OdontoSoft.Infrastructure.Repository.StoredProcedure;

namespace OdontoSoft.Infrastructure.Mapping;

/// <summary>
/// Perfiles de AutoMapper. Reemplazan los métodos manuales
/// <c>MapDtoToXxx(entity)</c> que vivían en cada DTO.
///
/// Reglas generales:
/// - El mapeo es bidireccional (DTO ↔ Entity) salvo donde se aclara.
/// - Las propiedades con nombres idénticos se mapean solas.
/// - Las custom (ej. <c>dto.DomicilioNumero → entity.DomicilioNumero</c>)
///   van con <c>ForMember</c>.
/// - Los nombres calculados (ej. <c>dto.Paciente = "Apellido, Nombre"</c>)
///   se calculan con <c>MapFrom</c> apuntando a un método del perfil.
/// </summary>
public class ApplicationProfile : Profile
{
  public ApplicationProfile()
  {
    // ── Paciente ─────────────────────────────────────────────
    // ObraSocial (la navegación) se ignora: la relación con el catálogo
    // va por ObraSocialId. El nombre (ObraSocialNombre) sí se copia, es
    // una columna de texto en el paciente para poder mostrarlo sin Include.
    CreateMap<PacienteDto, Paciente>()
      .ForMember(d => d.DomicilioNumero, o => o.MapFrom(s => s.DomicilioNumero))
      .ForMember(d => d.Telefono, o => o.MapFrom(s => s.Telefono))
      .ForMember(d => d.ObraSocial, o => o.Ignore());

    // ── Obra social ──────────────────────────────────────────
    // OJO: en AutoMapper 16 CreateMap es UNIDIRECCIONAL. El mapa
    // DTO → Entity no alcanza para el GET (que devuelve la entidad
    // mapeada al DTO), así que se registran los dos sentidos.
    // (En Paciente el sentido Entity → DTO funciona por el constructor
    // PacienteDto(Paciente), no por un type map.)
    CreateMap<ObraSocialDto, ObraSocial>();
    CreateMap<ObraSocial, ObraSocialDto>();

    // ── Profesional ──────────────────────────────────────────
    // ProfesionalDto.MapDtoToProfesional(profesional) tiene un
    // nombre confuso (en realidad mapea a Profesional). Lo preservamos
    // con la misma forma: DomicilioCalle → entity.Domicilio.
    //
    // Provincia/Localidad se ignoran a propósito: en el DTO son strings
    // (los nombres que ya vienen resueltos) y en la entidad son
    // navegaciones. Sin el Ignore, AutoMapper los mapea de string a
    // entidad y en un Update pisa la navegación por un objeto vacío.
    // La relación se resuelve por ProvinciaId / LocalidadId.
    CreateMap<ProfesionalDto, Profesional>()
      .ForMember(d => d.Domicilio, o => o.MapFrom(s => s.DomicilioCalle))
      .ForMember(d => d.Provincia, o => o.Ignore())
      .ForMember(d => d.Localidad, o => o.Ignore());

    // ── Turno ────────────────────────────────────────────────
    // TurnoDto → Turno: la VM tiene campos expandidos (PacienteObj,
    // ProfesionalObj) que no se persisten — sólo los FKs. La columna
    // UbicacionId se normaliza (0 → null) en el VM, no acá.
    CreateMap<TurnoDto, Turno>()
      .ForMember(d => d.HoraFin, o => o.MapFrom(s => s.HoraFin));

    // ── Presupuesto ──────────────────────────────────────────
    CreateMap<PresupuestoDto, Presupuesto>();

    // ── PresupuestoDetalle ───────────────────────────────────
    // Subtotal se calcula: Cantidad * PrecioUnitario. La VM lo manda
    // pre-calculado pero la entity lo recomputa en MapDtoToDetalle.
    CreateMap<PresupuestoDetalleDto, PresupuestoDetalle>()
      .ForMember(d => d.Subtotal, o => o.MapFrom(s => s.Cantidad * s.PrecioUnitario));

    // ── Pago ─────────────────────────────────────────────────
    CreateMap<PagoDto, Pago>();

    // ── FichaTratamiento ─────────────────────────────────────
    CreateMap<FichaTratamientoDto, FichaTratamiento>();

    // ── HistoriaClinica ──────────────────────────────────────
    CreateMap<HistoriaClinicaDto, HistoriaClinica>();

    // ── OdontogramaPieza ─────────────────────────────────────
    CreateMap<OdontogramaPiezaDto, OdontogramaPieza>();

    // ── Ubicacion ────────────────────────────────────────────
    CreateMap<UbicacionDto, Ubicacion>();

    // ── PacienteSummary (record interno de Infrastructure) ────
    // Mapeo de la salida del stored procedure `get_pacientes_for_turno`
    // al DTO que consume el front. Mismo shape de columnas que el
    // SELECT directo que hacía el SP antes (Id, Nombre, Apellido, Dni).
    CreateMap<PacienteSummary, PacienteDto>();
  }
}
