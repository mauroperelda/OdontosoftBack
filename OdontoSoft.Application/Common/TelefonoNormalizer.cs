using System.Linq;

namespace OdontoSoft.Application.Common;

/// <summary>
/// Normalización de teléfonos argentinos al formato E.164 que exige
/// WhatsApp ("5491133334444").
///
/// Vive en Application/Common porque lo usan dos capas: los services (para
/// agendar el recordatorio) y el repositorio de pacientes (para encontrar
/// al paciente que responde al WhatsApp).
/// </summary>
public static class TelefonoNormalizer
{
  /// <summary>
  /// Reglas:
  ///   1) se queda sólo con los dígitos;
  ///   2) saca el prefijo nacional ("011 3333-4444" → "11 3333-4444");
  ///   3) si ya trae el código de país (54) lo respeta;
  ///   4) saca el prefijo móvil legado "15" (15 11 3333-4444);
  ///   5) un número nacional de 10 dígitos lleva "549" (móvil con 9) o
  ///      "54" (móvil con 9 ya incluido) según cómo empiece.
  /// </summary>
  public static string NormalizarWhatsApp(string? crudo)
  {
    if (string.IsNullOrWhiteSpace(crudo)) return "";

    var digitos = new string(crudo.Where(char.IsDigit).ToArray());
    if (digitos.Length == 0) return "";

    // Prefijo nacional: "011 3333-4444" → "1133334444".
    if (digitos.StartsWith("0", System.StringComparison.Ordinal)) digitos = digitos.Substring(1);

    // Ya trae código de país.
    if (digitos.StartsWith("54", System.StringComparison.Ordinal))
    {
      // 54 + 10 dígitos sin el 9 del móvil → 549 + 10 dígitos.
      if (digitos.Length == 12) digitos = "549" + digitos.Substring(2);
      return digitos;
    }

    // Prefijo móvil legado "15": puede ir al principio ("15 11 3333-4444")
    // o después del código de área ("011 15 3333-4444").
    if (digitos.Length == 12)
    {
      if (digitos.StartsWith("15", System.StringComparison.Ordinal))
        digitos = digitos.Substring(2);
      else if (digitos.Substring(2, 2) == "15")
        digitos = digitos.Substring(0, 2) + digitos.Substring(4);
    }

    // 11 dígitos empezando con 9: móvil en formato internacional sin el país.
    if (digitos.Length == 11 && digitos.StartsWith("9", System.StringComparison.Ordinal))
      return "54" + digitos;

    // 10 dígitos: área + local. Le agregamos el 9 del móvil.
    if (digitos.Length == 10) return "549" + digitos;

    // No se puede inferir el código de país: se devuelve lo que hay y
    // la API de Meta lo rechaza con un error claro.
    return digitos;
  }

  /// <summary>
  /// Número local (el "local" sin código de país ni código de área) de un
  /// teléfono, sin importar en qué formato venga.
  ///
  /// Es la clave con la que se empareja un WhatsApp entrante con el celular
  /// del paciente, porque los dos lados pueden tener formatos distintos:
  /// el paciente lo cargó como "3534 25-6739" y Meta lo manda como
  /// "54 3534 15 256739" (prefijo móvil legado).
  ///
  /// Formatos que entiende:
  ///   "011 15 3534-2567"  → 3534256739
  ///   "3534256739"         → 3534256739
  ///   "5493534256739"      → 3534256739   (móvil con el 9)
  ///   "54353154256739"     → 3534256739   (legado de Meta)
  /// </summary>
  public static string Local(string? crudo)
  {
    var digitos = new string((crudo ?? "").Where(char.IsDigit).ToArray());
    if (digitos.Length == 0) return "";

    // Prefijo nacional: "011 3333-4444" → "11 3333-4444".
    if (digitos.StartsWith("0", StringComparison.Ordinal)) digitos = digitos.Substring(1);

    // Código de país.
    if (digitos.StartsWith("54", StringComparison.Ordinal)) digitos = digitos.Substring(2);

    // Móvil con el 9 del móvil adelante: "9 11 3333-4444" → "11 3333-4444".
    if (digitos.Length == 11 && digitos.StartsWith("9", StringComparison.Ordinal))
      digitos = digitos.Substring(1);

    // Prefijo móvil legado "15" al principio: "15 11 3333-4444".
    if (digitos.Length == 12 && digitos.StartsWith("15", StringComparison.Ordinal))
      digitos = digitos.Substring(2);

    // Prefijo móvil legado "15" después del código de área (que es como
    // Meta guarda los móviles argentinos): "353 15 4256739".
    if (digitos.Length == 12)
    {
      for (int i = 2; i <= 4; i++)
      {
        if (digitos.Substring(i, 2) == "15")
        {
          digitos = digitos.Substring(0, i) + digitos.Substring(i + 2);
          break;
        }
      }
    }

    return digitos;
  }

  /// <summary>
  /// Últimos N dígitos de un número ya normalizado (el "local" sin el código
  /// de país). Sirve para emparejar un WhatsApp entrante con el celular
  /// que tiene cargado el paciente, que puede estar en cualquier formato.
  /// </summary>
  public static string UltimosDigitos(string? telefono, int cantidad = 10)
  {
    var digitos = new string((telefono ?? "").Where(char.IsDigit).ToArray());
    if (digitos.Length <= cantidad) return digitos;
    return digitos.Substring(digitos.Length - cantidad);
  }

  /// <summary>
  /// Variantes equivalentes de un número argentino, en el orden en que
  /// conviene probarlas.
  ///
  /// WhatsApp (Meta) no compara el destinatario por número "real" sino por
  /// la cadena que tiene guardada, y para los móviles argentinos guarda un
  /// formato distinto al E.164 estándar: no usa el 9 sino el prefijo móvil
  /// legado "15" colocado **después** del código de área
  /// (54 + 353 + 15 + 4256739). Por eso una lista de destinatarios de prueba
  /// puede tener "54353154256739" mientras nosotros mandamos "5493534256739"
  /// y Meta responde (#131030) Recipient phone number not in allowed list.
  ///
  /// Se generan todas las formas razonables (con 9, sin 9 y legacy con áreas
  /// de 2, 3 y 4 dígitos) y el sender las prueba sólo cuando Meta rechaza
  /// por lista de destinatarios: en producción (negocio verificado) no hay
  /// lista y el primer intento siempre alcanza.
  /// </summary>
  public static IReadOnlyList<string> Variantes(string? crudo)
  {
    var lista = new List<string>();
    var moderna = NormalizarWhatsApp(crudo);
    if (string.IsNullOrEmpty(moderna)) return lista;

    void Agregar(string? valor)
    {
      if (!string.IsNullOrEmpty(valor) && !lista.Contains(valor)) lista.Add(valor);
    }

    Agregar(moderna); // 5493534256739 (E.164 con el 9)

    // Nacional sin el 9: 54 + 3534256739
    var nacional =(moderna.StartsWith("549", StringComparison.Ordinal))
      ? moderna.Substring(3)
      : moderna.StartsWith("54", StringComparison.Ordinal)
      ? moderna.Substring(2)
      : moderna;
    Agregar("54" + nacional);

    // Legacy: 54 + área + 15 + local. El área puede medir 2, 3 o 4 dígitos.
    if (nacional.Length == 10)
    {
      foreach (var largoArea in new[] { 3, 2, 4 })
      {
        if (largoArea >= nacional.Length) continue;
        var area = nacional.Substring(0, largoArea);
        var local = nacional.Substring(largoArea);
        Agregar("54" + area + "15" + local);
      }
    }

    return lista;
  }
}
