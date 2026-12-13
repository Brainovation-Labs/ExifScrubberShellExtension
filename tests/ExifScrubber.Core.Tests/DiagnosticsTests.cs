using ExifScrubber.Core.Application;
using ExifScrubber.Core.Diagnostics;

namespace ExifScrubber.Core.Tests;

public sealed class FileLoggerTests : IDisposable {
  private readonly string _directory = Directory.CreateTempSubdirectory("exifscrub-logs").FullName;

  public void Dispose() => Directory.Delete(_directory, recursive: true);

  [Fact]
  public void Release_mode_logs_information_without_stack_traces() {
    FileLogger logger = new(new DiagnosticsSettings(DebugMode: false, _directory), "test");

    logger.Debug("hidden detail");
    logger.Info("visible line");
    logger.Error("it broke", Thrown());

    string log = File.ReadAllText(logger.CurrentLogFile);
    Assert.DoesNotContain("hidden detail", log, StringComparison.Ordinal);
    Assert.Contains("INFO  [test ", log, StringComparison.Ordinal);
    Assert.Contains("visible line", log, StringComparison.Ordinal);
    Assert.Contains("InvalidOperationException (0x80131509): bad state", log, StringComparison.Ordinal);
    Assert.DoesNotContain(nameof(Thrown), log, StringComparison.Ordinal);
  }

  [Fact]
  public void Debug_mode_logs_debug_lines_and_stack_traces() {
    FileLogger logger = new(new DiagnosticsSettings(DebugMode: true, _directory), "test");

    logger.Debug("probe detail");
    logger.Error("it broke", Thrown());

    string log = File.ReadAllText(logger.CurrentLogFile);
    Assert.Contains("DEBUG [test ", log, StringComparison.Ordinal);
    Assert.Contains(nameof(Thrown), log, StringComparison.Ordinal); // the stack trace names the throwing method
  }

  [Fact]
  public void Logging_never_throws_when_the_directory_cannot_be_created() {
    string blocker = Path.Combine(_directory, "not-a-folder");
    File.WriteAllText(blocker, "a file where the log folder should be");
    FileLogger logger = new(new DiagnosticsSettings(DebugMode: true, Path.Combine(blocker, "Logs")), "test");

    logger.Error("goes nowhere", Thrown());
  }

  [Fact]
  public void Old_log_files_are_pruned() {
    string old = Path.Combine(_directory, "exifscrubber-20000101.log");
    string unrelated = Path.Combine(_directory, "notes.log");
    File.WriteAllText(old, "old");
    File.WriteAllText(unrelated, "keep");
    File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-(FileLogger.RetentionDays + 1)));
    File.SetLastWriteTimeUtc(unrelated, DateTime.UtcNow.AddDays(-(FileLogger.RetentionDays + 1)));

    new FileLogger(new DiagnosticsSettings(false, _directory), "test").Info("trigger");

    Assert.False(File.Exists(old));
    Assert.True(File.Exists(unrelated));
  }

  private static InvalidOperationException Thrown() {
    try {
      throw new InvalidOperationException("bad state");
    } catch (InvalidOperationException ex) {
      return ex;
    }
  }
}

public class DiagnosticsSettingsTests {
  private const string Dir = "logs";

  [Theory]
  [InlineData(null, null, null, false, false)] // nothing set: the build default
  [InlineData(null, null, null, true, true)]
  [InlineData(null, null, true, false, true)] // registry beats the build default
  [InlineData(null, "0", true, false, false)] // environment beats the registry
  [InlineData(null, "garbage", true, false, true)] // an unparseable value is ignored
  [InlineData(true, "0", false, false, true)] // an explicit override beats everything
  public void Sources_are_applied_in_precedence_order(bool? flag, string? env, bool? registry, bool buildDefault, bool expected) {
    DiagnosticsSettings settings = DiagnosticsSettings.Resolve(flag, _ => env, () => registry, buildDefault, Dir);

    Assert.Equal(expected, settings.DebugMode);
    Assert.Equal(expected ? LogLevel.Debug : LogLevel.Information, settings.MinimumLevel);
  }

  [Theory]
  [InlineData("1", true)]
  [InlineData(" TRUE ", true)]
  [InlineData("on", true)]
  [InlineData("0", false)]
  [InlineData("off", false)]
  [InlineData("", null)]
  [InlineData(null, null)]
  public void Flags_parse_leniently(string? value, bool? expected) => Assert.Equal(expected, DiagnosticsSettings.ParseFlag(value));
}

public class ErrorMessageTests {
  private static readonly Exception Error = new IOException("disk on fire");

  [Fact]
  public void Unexpected_error_hides_details_unless_debugging() {
    ErrorReport release = UserMessages.UnexpectedError(Error, includeDetails: false, logFile: @"C:\logs\today.log");
    ErrorReport debug = UserMessages.UnexpectedError(Error, includeDetails: true, logFile: null);

    Assert.Equal(@"C:\logs\today.log", release.LogFile);
    Assert.Null(release.Details);
    Assert.Contains(@"C:\logs\today.log", release.ToText(), StringComparison.Ordinal);
    Assert.DoesNotContain("disk on fire", release.ToText(), StringComparison.Ordinal);
    Assert.Null(debug.LogFile);
    Assert.Contains("System.IO.IOException: disk on fire", debug.Details, StringComparison.Ordinal);
    Assert.Contains("System.IO.IOException: disk on fire", debug.ToText(), StringComparison.Ordinal);
  }

  [Fact]
  public void Failure_list_adds_exception_details_only_in_debug_mode() {
    RemovalResult[] failures = [new(@"C:\a.jpg", RemovalOutcome.Failed, Error: "Access denied.", Exception: Error)];

    ErrorReport release = UserMessages.Failures(failures);
    ErrorReport debug = UserMessages.Failures(failures, includeDetails: true);

    Assert.Contains("a.jpg: Access denied.", release.Summary, StringComparison.Ordinal);
    Assert.Null(release.Details);
    Assert.DoesNotContain("IOException", release.ToText(), StringComparison.Ordinal);
    Assert.StartsWith("a.jpg:", debug.Details, StringComparison.Ordinal);
    Assert.Contains("System.IO.IOException", debug.ToText(), StringComparison.Ordinal);
  }

  [Fact]
  public void Report_text_keeps_the_parts_in_order_and_skips_missing_ones() {
    ErrorReport full = new("Summary.", @"C:\logs\today.log", "Stack.");
    ErrorReport bare = new("Summary.", null, null);

    string text = full.ToText();
    Assert.True(text.IndexOf("Summary.", StringComparison.Ordinal) < text.IndexOf(ErrorReport.LogFileCaption, StringComparison.Ordinal));
    Assert.True(text.IndexOf(@"C:\logs\today.log", StringComparison.Ordinal) < text.IndexOf(ErrorReport.DetailsCaption, StringComparison.Ordinal));
    Assert.Equal("Summary." + Environment.NewLine, bare.ToText());
  }

  [Fact]
  public void Exception_summary_includes_inner_exceptions() {
    InvalidOperationException outer = new("outer", new IOException("inner"));

    Assert.Equal(
        "InvalidOperationException (0x80131509): outer ---> IOException (0x80131620): inner",
        ExceptionFormatter.Describe(outer, includeStackTrace: false));
  }
}

/// <summary>Captures log entries in memory for assertions.</summary>
internal sealed class ListLogger : ILogger {
  public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

  public bool IsEnabled(LogLevel level) => true;

  public void Log(LogLevel level, string message, Exception? exception = null) => Entries.Add((level, message, exception));
}
