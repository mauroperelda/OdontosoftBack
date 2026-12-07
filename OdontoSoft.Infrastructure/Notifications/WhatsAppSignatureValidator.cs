using System;
using System.Security.Cryptography;
using System.Text;

namespace OdontoSoft.Infrastructure.Notifications;

/// <summary>
/// Valida la firma X-Hub-Signature-256 que Meta manda en cada webhook.
///
/// Sin esto, cualquiera que encuentre la URL del endpoint podría mandar un
/// POST fingiendo ser un paciente y confirmar turnos a su nombre.
/// La firma es HMAC-SHA256 del cuerpo crudo con el App Secret de la app.
/// </summary>
public static class WhatsAppSignatureValidator
{
  /// <summary>
  /// True si la firma es válida. Si no hay App Secret configurado, no se
  /// puede validar: en ese caso devuelve false (el endpoint rechaza el
  /// webhook) salvo que se permita explícitamente sin validación.
  /// </summary>
  public static bool EsValida(string? firmaRecibida, string cuerpoCrudo, string? appSecret)
  {
    if (string.IsNullOrWhiteSpace(appSecret)) return false;
    if (string.IsNullOrWhiteSpace(firmaRecibida)) return false;

    var esperada = "sha256=" + Calcular(cuerpoCrudo, appSecret);
    return ComparacionSegura(esperada, firmaRecibida);
  }

  /// <summary>Calcula la firma esperada (hex) del cuerpo.</summary>
  public static string Calcular(string cuerpoCrudo, string appSecret)
  {
    using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(appSecret));
    var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(cuerpoCrudo ?? ""));
    return Convert.ToHexString(hash).ToLowerInvariant();
  }

  /// <summary>Comparación en tiempo constante (evita ataques de tiempo).</summary>
  private static bool ComparacionSegura(string a, string b)
  {
    var bytesA = Encoding.UTF8.GetBytes(a);
    var bytesB = Encoding.UTF8.GetBytes(b);
    if (bytesA.Length != bytesB.Length) return false;
    return CryptographicOperations.FixedTimeEquals(bytesA, bytesB);
  }
}
