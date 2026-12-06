using OdontoSoft.Domain.Models;

namespace OdontoSoft.Contracts.Dtos
{
  public class HistoriaClinicaDto
  {
    public HistoriaClinicaDto()
    {
      Piezas = new List<OdontogramaPiezaDto>();
      Fichas = new List<FichaTratamientoDto>();
    }
    public HistoriaClinicaDto(HistoriaClinica h)
    {
      Id = h.Id;
      PacienteId = h.PacienteId;
      Paciente = h.Paciente?.Nombre + " " + h.Paciente?.Apellido;
      Alergias = h.Alergias;
      Medicamentos = h.Medicamentos;
      AntecedentesMedicos = h.AntecedentesMedicos;
      Observaciones = h.Observaciones;
      AntecedentesMedicosGrid = h.AntecedentesMedicosGrid;
      InterrogatorioCompleto = h.InterrogatorioCompleto;
      OtrosAntecedentesRespuestas = h.OtrosAntecedentesRespuestas;
      MedicoClinico = h.MedicoClinico;
      ClinicaDerivacion = h.ClinicaDerivacion;
      Sintomas = h.Sintomas;
      MomentosAzucarDiarios = h.MomentosAzucarDiarios;
      CalmaConAlgo = h.CalmaConAlgo;
      Traumatismos = h.Traumatismos;
      Dificultad = h.Dificultad;
      Anormalidad = h.Anormalidad;
      Lesiones = h.Lesiones;
      MovilidadDentaria = h.MovilidadDentaria;
      SitioMovilidadDentaria = h.SitioMovilidadDentaria;
      EstadoHigieneBucal = h.EstadoHigieneBucal;
      FirmaBase64 = h.FirmaBase64;
      FirmaFecha = h.FirmaFecha;
      Piezas = h.OdontogramaPiezas?
        .Select(p => new OdontogramaPiezaDto(p))
        .ToList() ?? new List<OdontogramaPiezaDto>();

      Fichas = h.FichasTratamiento?
        .Select(f => new FichaTratamientoDto(f))
        .ToList() ?? new List<FichaTratamientoDto>();
    }
    public int Id { get; set; }
    public int PacienteId { get; set; }
    public string? Paciente { get; set; }
    public string? Alergias { get; set; }
    public string? Medicamentos { get; set; }
    public string? AntecedentesMedicos { get; set; }
    public string? Observaciones { get; set; }

    // ── Antecedentes médicos ──────────────────────────────────
    public Dictionary<string, bool?>? AntecedentesMedicosGrid { get; set; }
    public bool? InterrogatorioCompleto { get; set; }

    // ── Otros antecedentes ─────────────────────────────────────
    public Dictionary<string, bool?>? OtrosAntecedentesRespuestas { get; set; }
    public string? MedicoClinico { get; set; }
    public string? ClinicaDerivacion { get; set; }

    // ── Síntomas y dolor ───────────────────────────────────────
    public Dictionary<string, bool?>? Sintomas { get; set; }
    public string? MomentosAzucarDiarios { get; set; }
    public string? CalmaConAlgo { get; set; }
    public string? Traumatismos { get; set; }

    // ── Examen clínico ─────────────────────────────────────────
    public Dictionary<string, bool?>? Dificultad { get; set; }
    public Dictionary<string, bool?>? Anormalidad { get; set; }
    public Dictionary<string, bool?>? Lesiones { get; set; }
    public string? MovilidadDentaria { get; set; }
    public string? SitioMovilidadDentaria { get; set; }
    public string? EstadoHigieneBucal { get; set; }

    // ── Firma del paciente ─────────────────────────────────────
    public string? FirmaBase64 { get; set; }
    public DateTime? FirmaFecha { get; set; }

    public List<OdontogramaPiezaDto>? Piezas { get; set; }
    public List<FichaTratamientoDto>? Fichas { get; set; }

    public void MapDtoToHistoriaClinica(HistoriaClinica h)
    {
      h.PacienteId = PacienteId;
      h.Alergias = Alergias;
      h.Medicamentos = Medicamentos;
      h.AntecedentesMedicos = AntecedentesMedicos;
      h.Observaciones = Observaciones;
      h.AntecedentesMedicosGrid = AntecedentesMedicosGrid;
      h.InterrogatorioCompleto = InterrogatorioCompleto;
      h.OtrosAntecedentesRespuestas = OtrosAntecedentesRespuestas;
      h.MedicoClinico = MedicoClinico;
      h.ClinicaDerivacion = ClinicaDerivacion;
      h.Sintomas = Sintomas;
      h.MomentosAzucarDiarios = MomentosAzucarDiarios;
      h.CalmaConAlgo = CalmaConAlgo;
      h.Traumatismos = Traumatismos;
      h.Dificultad = Dificultad;
      h.Anormalidad = Anormalidad;
      h.Lesiones = Lesiones;
      h.MovilidadDentaria = MovilidadDentaria;
      h.SitioMovilidadDentaria = SitioMovilidadDentaria;
      h.EstadoHigieneBucal = EstadoHigieneBucal;
      h.FirmaBase64 = FirmaBase64;
      h.FirmaFecha = FirmaFecha;
    }
  }
}
