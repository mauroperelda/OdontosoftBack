using OdontoSoft.Domain.Base;

namespace OdontoSoft.Domain.Models
{
  public class HistoriaClinica : AuditedEntity
  {
    public int PacienteId { get; set; }
    public Paciente Paciente { get; set; }
    public string? Alergias { get; set; }
    public string? Medicamentos { get; set; }
    public string? AntecedentesMedicos { get; set; }
    public string? Observaciones { get; set; }

    // ── Antecedentes médicos ──────────────────────────────────
    // Grilla de 24 ítems (alergia a drogas, anticoagulantes, hipertensión…).
    // Se guarda sólo lo que está marcado: la clave ausente es "sin consignar".
    public Dictionary<string, bool?>? AntecedentesMedicosGrid { get; set; }
    public bool? InterrogatorioCompleto { get; set; }

    // ── Otros antecedentes ─────────────────────────────────────
    // Preguntas sí/no: key ausente = sin responder, true = Sí, false = No.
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
    // PNG de la firma en base64 + fecha en que se firmó.
    public string? FirmaBase64 { get; set; }
    public DateTime? FirmaFecha { get; set; }

    public ICollection<FichaTratamiento> FichasTratamiento { get; set; }
    public ICollection<OdontogramaPieza> OdontogramaPiezas { get; set; }
    public ICollection<Periodontograma> Periodontogramas { get; set; }
    public ICollection<ImagenPaciente> ImagenesPaciente { get; set; }
    // ✅ Para que el browser muestre el nombre en la columna Paciente
    public string PacienteNombre => Paciente != null
        ? $"{Paciente.Apellido}, {Paciente.Nombre}"
        : string.Empty;
  }
}
