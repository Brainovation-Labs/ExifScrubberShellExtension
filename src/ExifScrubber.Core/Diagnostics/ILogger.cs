namespace ExifScrubber.Core.Diagnostics;

public enum LogLevel {
  Debug,
  Information,
  Warning,
  Error,
}

/// <summary>
/// Minimal logging abstraction. Implementations must never throw: logging runs inside Explorer,
/// and a failure to write a log line must not turn into a failure of the command itself.
/// </summary>
public interface ILogger {
  bool IsEnabled(LogLevel level);

  void Log(LogLevel level, string message, Exception? exception = null);
}

public static class LoggerExtensions {
  public static void Debug(this ILogger logger, string message, Exception? exception = null) => logger.Log(LogLevel.Debug, message, exception);

  public static void Info(this ILogger logger, string message) => logger.Log(LogLevel.Information, message);

  public static void Warn(this ILogger logger, string message, Exception? exception = null) => logger.Log(LogLevel.Warning, message, exception);

  public static void Error(this ILogger logger, string message, Exception? exception = null) => logger.Log(LogLevel.Error, message, exception);
}

/// <summary>Discards everything. The default wherever a logger is optional.</summary>
public sealed class NullLogger : ILogger {
  public static readonly NullLogger Instance = new();

  private NullLogger() {
  }

  public bool IsEnabled(LogLevel level) => false;

  public void Log(LogLevel level, string message, Exception? exception = null) {
  }
}
