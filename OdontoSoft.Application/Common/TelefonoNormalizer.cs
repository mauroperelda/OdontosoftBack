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
}
