using ExifScrubber.Core;
using ExifScrubber.Core.Application;
using ExifScrubber.Core.Diagnostics;
using ExifScrubber.ShellExtension.Commands;
using ExifScrubber.ShellExtension.UI;

namespace ExifScrubber.ShellExtension.ComServer;

/// <summary>Composition root: the only place the shell extension's object graph is wired together.</summary>
internal static class CompositionRoot {
  private const string LogComponent = "shell";

  static CompositionRoot() {
    // Last resort. Every entry point and the worker thread catch their own exceptions, so this should
    // never fire; if it does, the host process is about to terminate and the log is the only record.
    // The handler only sees exceptions from this module's runtime, not from Explorer itself.
    AppDomain.CurrentDomain.UnhandledException += (_, e) => {
      if (e.ExceptionObject is Exception ex) {
        CreateLogger().Error("Unhandled exception; the host process will terminate.", ex);
      }
    };
  }

  /// <summary>
  /// Builds a command object. Explorer creates one each time it builds the context menu, so settings
  /// (including debug mode) are read fresh and a change applies to the next right-click.
  /// </summary>
  public static object CreateExplorerCommand() {
    DiagnosticsSettings settings = DiagnosticsSettings.Resolve();
    FileLogger logger = new(settings, LogComponent);
    MessageBoxUserInteraction interaction = new(settings, logger);
    RemoveMetadataWorkflow workflow = new(MetadataRemover.CreateDefault(logger), interaction, logger);
    string? iconPath = ModuleInfo.Directory is { } directory ? Path.Combine(directory, ShellExtensionIdentity.IconFileName) : null;
    return new RemoveMetadataCommand(workflow, interaction, logger, iconPath is not null && File.Exists(iconPath) ? iconPath : null);
  }

  /// <summary>A logger for code that runs before a command object exists (the COM entry points).</summary>
  public static ILogger CreateLogger() => new FileLogger(DiagnosticsSettings.Resolve(), LogComponent);
}
