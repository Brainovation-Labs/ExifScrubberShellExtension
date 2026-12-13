using System.Globalization;
using System.Text;

namespace ExifScrubber.Core.Diagnostics;

public static class ExceptionFormatter {
  /// <summary>
  /// Describes an exception. With <paramref name="includeStackTrace"/> this is the full
  /// <see cref="Exception.ToString"/> output (inner exceptions and stack traces); without it, one line per
  /// exception in the chain with its type, HRESULT and message.
  /// </summary>
  public static string Describe(Exception exception, bool includeStackTrace) {
    ArgumentNullException.ThrowIfNull(exception);
    if (includeStackTrace) {
      return exception.ToString();
    }

    StringBuilder text = new();
    for (Exception? current = exception; current is not null; current = current.InnerException) {
      if (text.Length > 0) {
        text.Append(" ---> ");
      }

      text.Append(current.GetType().Name)
          .Append(" (0x").Append(current.HResult.ToString("X8", CultureInfo.InvariantCulture)).Append("): ")
          .Append(current.Message);
    }

    return text.ToString();
  }
}
