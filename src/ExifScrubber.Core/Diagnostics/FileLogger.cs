using System.Globalization;
using System.Text;

namespace ExifScrubber.Core.Diagnostics;

/// <summary>
/// Appends to one log file per day in <see cref="DiagnosticsSettings.LogDirectory"/>, for example
/// <c>exifscrubber-20261212.log</c>. Files older than <see cref="RetentionDays"/> are deleted the first time
/// a process writes to the folder.
/// </summary>
/// <remarks>
/// Several processes can write at once (Explorer, the COM surrogate, the CLI), so every entry opens the file
/// in append mode with sharing, writes one buffer and closes it again. That is slower than holding the file
/// open, but the volume is a handful of lines per click, and nothing stays locked between clicks.
/// </remarks>
public sealed class FileLogger : ILogger {
  public const int RetentionDays = 14;
  private const string FilePrefix = "exifscrubber-";

  private static readonly Lock Gate = new();
  private static readonly HashSet<string> PrunedDirectories = new(StringComparer.OrdinalIgnoreCase);

  private readonly DiagnosticsSettings _settings;
  private readonly string _component;
  private readonly TimeProvider _clock;

  /// <param name="component">A short name for the host, written on every line (for example "shell" or "cli").</param>
  public FileLogger(DiagnosticsSettings settings, string component, TimeProvider? clock = null) {
    _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    _component = component ?? throw new ArgumentNullException(nameof(component));
    _clock = clock ?? TimeProvider.System;
  }

  /// <summary>The file today's entries go to.</summary>
  public string CurrentLogFile => Path.Combine(
      _settings.LogDirectory, FilePrefix + _clock.GetLocalNow().ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".log");

  public bool IsEnabled(LogLevel level) => level >= _settings.MinimumLevel;

  public void Log(LogLevel level, string message, Exception? exception = null) {
    if (!IsEnabled(level)) {
      return;
    }

    try {
      byte[] entry = Encoding.UTF8.GetBytes(Format(level, message, exception));
      lock (Gate) {
        Directory.CreateDirectory(_settings.LogDirectory);
        PruneOnce();
        using FileStream stream = new(CurrentLogFile, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        stream.Write(entry);
      }
#pragma warning disable CA1031 // Logging must never break the caller.
    } catch (Exception) {
#pragma warning restore CA1031
    }
  }

  private string Format(LogLevel level, string message, Exception? exception) {
    StringBuilder line = new StringBuilder()
        .Append(_clock.GetLocalNow().ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture))
        .Append(' ').Append(LevelName(level))
        .Append(" [").Append(_component)
        .Append(' ').Append(Environment.ProcessId.ToString(CultureInfo.InvariantCulture))
        .Append(':').Append(Environment.CurrentManagedThreadId.ToString(CultureInfo.InvariantCulture))
        .Append("] ").Append(message)
        .AppendLine();

    if (exception is not null) {
      foreach (string detail in ExceptionFormatter.Describe(exception, _settings.DebugMode).Split('\n')) {
        line.Append("    ").AppendLine(detail.TrimEnd('\r'));
      }
    }

    return line.ToString();
  }

  private static string LevelName(LogLevel level) => level switch {
    LogLevel.Debug => "DEBUG",
    LogLevel.Information => "INFO ",
    LogLevel.Warning => "WARN ",
    _ => "ERROR",
  };

  private void PruneOnce() {
    if (!PrunedDirectories.Add(_settings.LogDirectory)) {
      return;
    }

    DateTime cutoff = _clock.GetUtcNow().UtcDateTime.AddDays(-RetentionDays);
    foreach (string file in Directory.EnumerateFiles(_settings.LogDirectory, FilePrefix + "*.log")) {
      try {
        if (File.GetLastWriteTimeUtc(file) < cutoff) {
          File.Delete(file);
        }
#pragma warning disable CA1031 // Another process may be writing to it; try again next time.
      } catch (Exception) {
#pragma warning restore CA1031
      }
    }
  }
}
