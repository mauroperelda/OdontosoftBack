using OdontoSoft.Domain.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace OdontoSoft.API.Pdf;

/// <summary>
/// Arma el PDF de la Historia Clínica del paciente.
///
/// Vive en la capa de presentación (API) porque es una decisión de
/// maquetación, no de negocio: el controller trae los datos y esta clase
/// los compone.
///
/// La grilla de antecedentes se imprime con "[X]" / "[ ]" en vez de los
/// glifos ☑ / ☐: la fuente que trae QuestPDF (Lato) no los tiene y
/// quedarían en blanco.
/// </summary>
public static class HistoriaClinicaPdfBuilder
{
  private static readonly Color Violeta = Color.FromHex("#4F46E5");
  private static readonly Color Azul = Color.FromHex("#2563EB");
  private static readonly Color GrisOscuro = Color.FromHex("#1F2937");
  private static readonly Color GrisMedio = Color.FromHex("#64748B");
  private static readonly Color GrisClaro = Color.FromHex("#E2E8F0");
  private static readonly Color FondoTarjeta = Color.FromHex("#F1F5F9");
  private static readonly Color FondoFila = Color.FromHex("#F8FAFC");

  // ── Ítems de la grilla de antecedentes médicos ──────────────────
  // Mismo orden y keys que src/utils/historiaClinica.js del front.
  private static readonly (string Key, string Label)[] Antecedentes =
  {
    ("alergiaDrogas", "¿Es alérgico a alguna droga?"),
    ("cicatrizaMal", "¿Cicatriza bien?"),
    ("fiebreReumatica", "¿Antecedentes de fiebre reumática?"),
    ("problemasCardiacos", "¿Problemas cardíacos?"),
    ("tomaAnticoagulantes", "¿Toma aspirinas/anticoagulantes?"),
    ("hipertension", "¿Hipertensión?"),
    ("chagas", "¿Chagas?"),
    ("problemasRenales", "¿Problemas renales?"),
    ("ulceraGastrica", "¿Úlcera gástrica?"),
    ("hepatitis", "Hepatitis"),
    ("problemasHepaticos", "¿Problemas hepáticos?"),
    ("convulsiones", "¿Convulsiones?"),
    ("epilepsia", "¿Epilepsia?"),
    ("sifilisGonorrea", "¿Ha tenido sífilis o gonorrea?"),
    ("otrasInfectocontagiosas", "¿Otras enfermedades infecto-contagiosas?"),
    ("transfusiones", "¿Tuvo transfusiones?"),
    ("fueOperado", "¿Fue operado alguna vez?"),
    ("fuma", "¿Fuma?"),
    ("problemasRespiratorios", "¿Tiene problemas respiratorios?"),
    ("embarazo", "Embarazo"),
    ("tomaMedicacion", "¿Toma medicación?"),
    ("molestiaAlHacerDeporte", "¿Siente molestia al realizarlo?"),
    ("bajoTratamientoMedico", "¿Bajo tratamiento médico?"),
  };

  private static readonly (string Key, string Label)[] OtrosAntecedentes =
  {
    ("sufreEnfermedad", "¿Sufre alguna enfermedad?"),
    ("tomaMedicamento", "¿Toma algún medicamento?"),
    ("consumoMedicamentos5Anios", "¿Consumió medicamentos en los últimos 5 años?"),
    ("realizaDeporte", "¿Realiza algún deporte?"),
    ("otrosAntecedentesConstancia", "Otros antecedentes a dejar constancia"),
    ("tratamientosAlternativos", "Tratamientos especiales (homeopatía, acupuntura, etc.)"),
  };

  private static readonly (string Key, string Label)[] Sintomas =
  {
    ("tuvoDolor", "¿Tuvo dolor?"),
    ("sangranEncias", "¿Sangran las encías?"),
    ("salePus", "¿Sale pus?"),
  };

  private static readonly (string Key, string Label)[] Dificultad =
  {
    ("hablar", "Hablar"),
    ("masticar", "Masticar"),
    ("abrirBoca", "Abrir la boca"),
    ("tragar", "Tragar"),
  };

  private static readonly (string Key, string Label)[] Anormalidad =
  {
    ("labios", "Labios"),
    ("lengua", "Lengua"),
    ("paladar", "Paladar"),
    ("pisoBoca", "Piso de la boca"),
    ("carrillos", "Carrillos"),
  };

  private static readonly (string Key, string Label)[] Lesiones =
  {
    ("manchas", "Manchas"),
    ("abultamientos", "Abultamientos"),
    ("ulceraciones", "Ulceraciones"),
    ("ampollas", "Ampollas"),
  };

  private const string DeclaracionJurada =
    "El/La paciente declara bajo juramento que la información consignada en la presente historia clínica " +
    "es verdadera y completa, y que no ha omitido ningún dato de importancia para su tratamiento odontológico.";

  public static byte[] Build(
    HistoriaClinica hc,
    Paciente? paciente,
    Ubicacion? ubicacion,
    string? usuario,
    DateTime emitida)
  {
    var documento = Document.Create(contenedor =>
    {
      contenedor.Page(pagina =>
      {
        pagina.Size(PageSizes.A4);
        pagina.Margin(0);
        pagina.DefaultTextStyle(t => t.FontSize(9));

        pagina.Header().ShowOnce().Element(c => BandaTitulo(c, emitida));
        pagina.Content().Padding(20).Element(c => Contenido(c, hc, paciente, ubicacion));
        pagina.Footer().Padding(12).Element(c => Pie(c, usuario, emitida));
      });
    });

    return documento.GeneratePdf();
  }

  // ── Banda superior con el título ───────────────────────────────
  private static void BandaTitulo(IContainer contenedor, DateTime emitida)
  {
    contenedor.Background(Violeta).Padding(20).Row(fila =>
    {
      fila.RelativeItem().Column(columna =>
      {
        columna.Item().Text("Historia Clínica Odontológica")
          .Bold().FontSize(19).FontColor(Colors.White);
        columna.Item().Text("Declaración Jurada del Paciente")
          .FontSize(9.5f).FontColor(Colors.White);
      });

      fila.ConstantItem(110).Column(columna =>
      {
        columna.Item().Text("Fecha").FontSize(8).FontColor(Colors.White);
        columna.Item().Text(emitida.ToString("dd/MM/yyyy")).FontSize(11).FontColor(Colors.White);
      });
    });
  }

  // ── Pie de página ──────────────────────────────────────────────
  private static void Pie(IContainer contenedor, string? usuario, DateTime emitida)
  {
    contenedor.BorderTop(1).BorderColor(GrisClaro).PaddingTop(6).Row(fila =>
    {
      fila.RelativeItem().Text(
        $"OdontoSoft — Historia Clínica Odontológica  ·  Emitido por {usuario ?? "sistema"} el {emitida:dd/MM/yyyy HH:mm}")
        .FontSize(7).FontColor(GrisMedio);
      fila.ConstantItem(80).AlignRight().Text(texto =>
      {
        texto.DefaultTextStyle(t => t.FontSize(7).FontColor(GrisMedio));
        texto.Span("Página ");
        texto.CurrentPageNumber();
        texto.Span(" de ");
        texto.TotalPages();
      });
    });
  }

  // ── Contenido ───────────────────────────────────────────────────
  private static void Contenido(
    IContainer contenedor,
    HistoriaClinica hc,
    Paciente? paciente,
    Ubicacion? ubicacion)
  {
    contenedor.Column(columna =>
    {
      columna.Spacing(4);

      columna.Item().Element(c => DatosPaciente(c, paciente, ubicacion));

      // ── Antecedentes médicos ────────────────────────────────
      columna.Item().Element(c => TituloSeccion(c, "Antecedentes Médicos"));
      columna.Item().Element(c => TablaAntecedentes(c, hc));

      // ── Síntomas y dolor ─────────────────────────────────────
      columna.Item().Element(c => TituloSeccion(c, "Síntomas y Dolor"));
      columna.Item().Element(c => TablaPreguntas(c, Sintomas
        .Select(s => (s.Label, Respuesta(hc.Sintomas, s.Key), (string?)null))));

      // ── Examen clínico ──────────────────────────────────────
      columna.Item().ShowEntire().Element(c =>
      {
        c.Column(interna =>
        {
          interna.Item().Element(x => TituloSeccion(x, "Examen Clínico"));
          interna.Item().Element(x => Subtitulo(x, "¿Dificultad para...?"));
          interna.Item().Element(x => GridSiNo(x, Dificultad, hc.Dificultad));
          interna.Item().Element(x => Subtitulo(x, "¿Anormalidad en...?"));
          interna.Item().Element(x => GridSiNo(x, Anormalidad, hc.Anormalidad));
          interna.Item().Element(x => Subtitulo(x, "Tipo de lesiones:"));
          interna.Item().Element(x => GridSiNo(x, Lesiones, hc.Lesiones));
        });
      });

      // ── Firma ────────────────────────────────────────────────
      // KeepTogether: el bloque (texto + recuadro de firma) no se parte
      // entre dos páginas, que dejaba una hoja final casi vacía.
      columna.Item().PaddingTop(12).ShowEntire().Element(c => BloqueFirma(c, hc));
    });
  }

  // ── Card con los datos del paciente ────────────────────────────
  private static void DatosPaciente(IContainer contenedor, Paciente? paciente, Ubicacion? ubicacion)
  {
    contenedor.Background(FondoTarjeta).Padding(14).Column(columna =>
    {
      columna.Item().Text("DATOS DEL PACIENTE").Bold().FontSize(10).FontColor(GrisOscuro);
      columna.Item().PaddingTop(4).PaddingBottom(8)
        .BorderBottom(1).BorderColor(GrisClaro);

      var datos = new List<(string Etiqueta, string? Valor)>
      {
        ("Apellido y nombre", paciente == null
          ? null
          : $"{paciente.Apellido}, {paciente.Nombre}"),
        ("DNI", paciente?.Dni),
        ("Fecha de nacimiento", paciente?.FechaNacimiento?.ToString("dd/MM/yyyy")),
        ("Teléfono", paciente?.Celular),
        ("Profesión / actividad", null),
        ("Domicilio", paciente?.DomicilioCalle),
        ("Localidad", paciente?.Localidad?.Descripcion),
        ("Obra social", paciente == null
          ? null
          : paciente.TieneObraSocial ? (paciente.ObraSocialNombre ?? "Sí") : "Particular"),
        ("Plan", null),
        ("Nro. afiliado", null),
      };

      columna.Item().Table(tabla =>
      {
        tabla.ColumnsDefinition(columnas =>
        {
          for (int i = 0; i < 3; i++) columnas.RelativeColumn();
        });

        for (int i = 0; i < datos.Count; i += 3)
        {
          for (int col = 0; col < 3; col++)
          {
            var dato = i + col < datos.Count ? datos[i + col] : (null, null);
            tabla.Cell().PaddingBottom(7).PaddingRight(8).Element(c =>
              CeldaDato(c, dato.Etiqueta, dato.Valor,
                negrita: col == 0 && i == 0));
          }
        }
      });
    });
  }

  private static void CeldaDato(
    IContainer contenedor, string? etiqueta, string? valor, bool negrita = false)
  {
    contenedor.Column(columna =>
    {
      if (!string.IsNullOrWhiteSpace(etiqueta))
        columna.Item().Text(etiqueta.ToUpperInvariant())
          .FontSize(6.8f).FontColor(GrisMedio).LetterSpacing(0.04f);
      var texto = columna.Item().Text(string.IsNullOrWhiteSpace(valor) ? "—" : valor)
        .FontSize(9.5f)
        .FontColor(string.IsNullOrWhiteSpace(valor) ? GrisMedio : Colors.Black);
      if (negrita) texto.SemiBold();
    });
  }

  // ── Títulos ────────────────────────────────────────────────────
  private static void TituloSeccion(IContainer contenedor, string titulo)
  {
    contenedor.PaddingTop(12).PaddingBottom(5)
      .BorderBottom(1.2f).BorderColor(Azul)
      .Text(titulo).Bold().FontSize(12).FontColor(Azul);
  }

  private static void Subtitulo(IContainer contenedor, string titulo)
  {
    contenedor.PaddingTop(7).PaddingBottom(3)
      .Text(titulo).SemiBold().FontSize(9.5f).FontColor(GrisOscuro);
  }

  // ── Tabla de antecedentes (Pregunta | Resp. | Detalle) ────────
  private static void TablaAntecedentes(IContainer contenedor, HistoriaClinica hc)
  {
    var otros = hc.OtrosAntecedentesRespuestas;
    var grilla = hc.AntecedentesMedicosGrid;

    var filas = new List<(string Pregunta, string? Respuesta, string? Detalle)>();

    // Preguntas sí/no de "otros antecedentes" + los textos libres que las
    // acompañan, y después la grilla de 24 antecedentes.
    filas.Add(("¿Sufre alguna enfermedad?", Respuesta(otros, "sufreEnfermedad"), null));
    filas.Add(("¿Toma algún medicamento?", Respuesta(otros, "tomaMedicamento"), null));
    filas.Add(("¿Consumió medicamentos en los últimos 5 años?", Respuesta(otros, "consumoMedicamentos5Anios"), null));
    filas.Add(("¿Realiza algún deporte?", Respuesta(otros, "realizaDeporte"), null));
    filas.Add(("¿Siente molestia al realizarlo?", Respuesta(grilla, "molestiaAlHacerDeporte"), null));
    filas.Add(("¿Es alérgico a alguna droga?", Respuesta(grilla, "alergiaDrogas"), hc.Alergias));
    filas.Add(("¿Cicatriza bien?", Respuesta(grilla, "cicatrizaMal"), null));
    filas.Add(("¿Antecedentes de fiebre reumática?", Respuesta(grilla, "fiebreReumatica"), null));
    filas.Add(("¿Problemas cardíacos?", Respuesta(grilla, "problemasCardiacos"), null));
    filas.Add(("¿Toma aspirinas/anticoagulantes?", Respuesta(grilla, "tomaAnticoagulantes"), null));
    filas.Add(("¿Hipertensión?", Respuesta(grilla, "hipertension"), null));
    filas.Add(("Medicación", null, hc.Medicamentos));
    filas.Add(("¿Chagas?", Respuesta(grilla, "chagas"), null));
    filas.Add(("¿Problemas renales?", Respuesta(grilla, "problemasRenales"), null));
    filas.Add(("Tratamiento", null, null));
    filas.Add(("¿Úlcera gástrica?", Respuesta(grilla, "ulceraGastrica"), null));
    filas.Add(("Hepatitis", Respuesta(grilla, "hepatitis"), null));
    filas.Add(("¿Problemas hepáticos?", Respuesta(grilla, "problemasHepaticos"), null));
    filas.Add(("¿Convulsiones?", Respuesta(grilla, "convulsiones"), null));
    filas.Add(("¿Epilepsia?", Respuesta(grilla, "epilepsia"), null));
    filas.Add(("¿Ha tenido sífilis o gonorrea?", Respuesta(grilla, "sifilisGonorrea"), null));
    filas.Add(("¿Otras enfermedades infecto-contagiosas?", Respuesta(grilla, "otrasInfectocontagiosas"), null));
    filas.Add(("¿Tuvo transfusiones?", Respuesta(grilla, "transfusiones"), null));
    filas.Add(("¿Fue operado alguna vez?", Respuesta(grilla, "fueOperado"), null));
    filas.Add(("¿Fuma?", Respuesta(grilla, "fuma"), null));
    filas.Add(("¿Tiene problemas respiratorios?", Respuesta(grilla, "problemasRespiratorios"), null));
    filas.Add(("Embarazo", Respuesta(grilla, "embarazo"), null));
    filas.Add(("Antecedentes médicos adicionales", null, hc.AntecedentesMedicos));
    filas.Add(("Tratamientos especiales (homeopatía, acupuntura, etc.)", Respuesta(otros, "tratamientosAlternativos"), null));
    filas.Add(("Médico clínico", null, hc.MedicoClinico));
    filas.Add(("Clínica/Hospital para derivación", null, hc.ClinicaDerivacion));

    TablaPreguntas(contenedor, filas);
  }

  private static void TablaPreguntas(
    IContainer contenedor,
    IEnumerable<(string Pregunta, string? Respuesta, string? Detalle)> filas)
  {
    contenedor.Table(tabla =>
    {
      tabla.ColumnsDefinition(columnas =>
      {
        columnas.RelativeColumn(6);
        columnas.ConstantColumn(48);
        columnas.RelativeColumn(3);
      });

      // Cabecera
      tabla.Cell().Background(GrisOscuro).Padding(6).Element(c =>
        c.Text("Pregunta").Bold().FontSize(8.5f).FontColor(Colors.White));
      tabla.Cell().Background(GrisOscuro).Padding(6).Element(c =>
        c.Text("Resp.").Bold().FontSize(8.5f).FontColor(Colors.White));
      tabla.Cell().Background(GrisOscuro).Padding(6).Element(c =>
        c.Text("Detalle").Bold().FontSize(8.5f).FontColor(Colors.White));

      var indice = 0;
      foreach (var fila in filas)
      {
        var fondo = indice % 2 == 0 ? Colors.Transparent : FondoFila;
        var respuesta = fila.Respuesta ?? "—";
        var detalle = string.IsNullOrWhiteSpace(fila.Detalle) ? "—" : fila.Detalle;

        tabla.Cell().Background(fondo).PaddingVertical(5).PaddingHorizontal(6).Element(c =>
          c.Text(fila.Pregunta).FontSize(9).FontColor(GrisOscuro));
        tabla.Cell().Background(fondo).PaddingVertical(5).PaddingHorizontal(6).Element(c =>
          c.Text(respuesta).FontSize(9).SemiBold()
            .FontColor(respuesta == "—" ? GrisMedio : Colors.Black));
        tabla.Cell().Background(fondo).PaddingVertical(5).PaddingHorizontal(6).Element(c =>
          c.Text(detalle).FontSize(9)
            .FontColor(detalle == "—" ? GrisMedio : Colors.Black));

        indice++;
      }
    });
  }

  // ── Grilla de Sí/No en 3 columnas (examen clínico) ─────────────
  private static void GridSiNo(
    IContainer contenedor,
    (string Key, string Label)[] items,
    Dictionary<string, bool?>? valores)
  {
    contenedor.Column(columna =>
    {
      // Se reparte de a 3 por fila (como en la planilla impresa): el
      // primer ítem de cada grupo de 3 va en la primera columna.
      for (int i = 0; i < items.Length; i += 3)
      {
        var trozo = items.Skip(i).Take(3).ToArray();
        columna.Item().PaddingBottom(4).Row(fila =>
        {
          for (int col = 0; col < 3; col++)
          {
            var indice = col;
            fila.RelativeItem().Column(interna =>
            {
              if (indice >= trozo.Length) return;
              var item = trozo[indice];
              var respuesta = Respuesta(valores, item.Key);
              interna.Item().Text(texto =>
              {
                texto.DefaultTextStyle(t => t.FontSize(9).FontColor(GrisOscuro));
                texto.Span("●  ").FontColor(GrisClaro);
                texto.Span($"{item.Label}: ");
                texto.Span(respuesta).SemiBold()
                  .FontColor(respuesta == "—" ? GrisMedio : Colors.Black);
              });
            });
          }
        });
      }
    });
  }

  // ── Firma ──────────────────────────────────────────────────────
  private static void BloqueFirma(IContainer contenedor, HistoriaClinica hc)
  {
    var imagen = DecodificarFirma(hc.FirmaBase64);

    contenedor.Row(fila =>
    {
      fila.RelativeItem().Column(columna =>
      {
        columna.Item().Text("Firma del Paciente").SemiBold().FontSize(10).FontColor(GrisOscuro);
        columna.Item().PaddingTop(4).Text(DeclaracionJurada).FontSize(8.5f).FontColor(GrisMedio);
      });

      fila.ConstantItem(220).Column(columna =>
      {
        columna.Item().Element(c =>
        {
          c.Border(1).BorderColor(GrisClaro).Padding(8).Column(interna =>
          {
            if (imagen != null)
            {
              interna.Item().Height(75).Image(imagen).FitArea();
            }
            interna.Item().PaddingTop(5).BorderTop(1).BorderColor(GrisMedio)
              .Text("Firma del Paciente").FontSize(8).FontColor(GrisMedio).AlignCenter();
          });
        });

        columna.Item().PaddingTop(3).AlignRight().Text(
          hc.FirmaFecha.HasValue
            ? $"Firmado el {hc.FirmaFecha.Value:dd/MM/yyyy}"
            : "Sin firmar")
          .FontSize(7.5f).FontColor(GrisMedio);
      });
    });
  }

  /// <summary>
  /// La firma se guarda como data URL ("data:image/png;base64,...") desde el
  /// canvas del front, pero también se acepta el base64 pelado.
  ///
  /// Devuelve null si no hay firma o si el contenido no es una imagen
  /// decodificable: una firma corrupta no debe romper el PDF entero.
  /// </summary>
  private static byte[]? DecodificarFirma(string? base64)
  {
    if (string.IsNullOrWhiteSpace(base64)) return null;

    var datos = base64;
    var coma = datos.IndexOf(',');
    if (datos.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && coma > 0)
      datos = datos[(coma + 1)..];

    byte[] bytes;
    try
    {
      bytes = Convert.FromBase64String(datos);
    }
    catch (FormatException)
    {
      return null;
    }

    if (bytes.Length == 0) return null;

    // Se prueba decodificar la imagen con el propio decodificador de
    // QuestPDF: si el contenido está corrupto, se descarta la firma en vez
    // de romper el PDF completo.
    try
    {
      var probe = QuestPDF.Infrastructure.Image.FromBinaryData(bytes);
      return bytes;
    }
    catch
    {
      return null;
    }
  }

  /// <summary>
  /// "Sí" / "No" / "—" (sin consignar). La clave ausente es sin consignar.
  /// </summary>
  private static string? Respuesta(Dictionary<string, bool?>? valores, string key)
  {
    if (valores == null || !valores.TryGetValue(key, out var valor)) return "—";
    if (valor == null) return "—";
    return valor == true ? "Sí" : "No";
  }
}
