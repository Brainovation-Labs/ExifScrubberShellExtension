using Microsoft.Win32;

namespace ExifScrubber.Core.Diagnostics;

/// <summary>
/// Whether debug mode is on and where logs go. Debug mode lowers the log level to Debug and adds full
/// stack traces to the log and to error messages shown to the user.
/// </summary>
/// <remarks>
/// Debug mode is a runtime switch rather than a build flag so it can be turned on for an installed
/// Release build without rebuilding. The first source that says anything wins:
/// <list type="number">
///   <item>an explicit override (the CLI's <c>--debug</c> option);</item>
///   <item>the <c>EXIFSCRUBBER_DEBUG</c> environment variable (<c>1</c>/<c>true</c> or <c>0</c>/<c>false</c>);</item>
///   <item>the <c>DebugMode</c> DWORD under <c>HKCU\Software\EXIF Scrubber</c>;</item>
///   <item>the build configuration: on for Debug builds, off for Release.</item>
/// </list>
/// Explorer only reads its environment at sign-in, so the registry value is the practical switch for
/// the shell extension. It is read every time the context menu is built, so a change applies at once.
/// </remarks>
public sealed record DiagnosticsSettings(bool DebugMode, string LogDirectory) {
  public const string EnvironmentVariable = "EXIFSCRUBBER_DEBUG";
  public const string RegistryKeyPath = @"Software\EXIF Scrubber";
  public const string RegistryValueName = "DebugMode";

#if DEBUG
  internal const bool BuildDefault = true;
#else
  internal const bool BuildDefault = false;
#endif

  public static string DefaultLogDirectory { get; } = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EXIF Scrubber", "Logs");

  public LogLevel MinimumLevel => DebugMode ? LogLevel.Debug : LogLevel.Information;

  /// <summary>Resolves the settings from the sources listed in the remarks. Never throws.</summary>
  public static DiagnosticsSettings Resolve(bool? debugOverride = null) =>
      Resolve(debugOverride, Environment.GetEnvironmentVariable, ReadRegistryFlag, BuildDefault, DefaultLogDirectory);

  internal static DiagnosticsSettings Resolve(
      bool? debugOverride, Func<string, string?> environment, Func<bool?> registry, bool buildDefault, string logDirectory) {
    bool debug = debugOverride ?? ParseFlag(environment(EnvironmentVariable)) ?? registry() ?? buildDefault;
    return new DiagnosticsSettings(debug, logDirectory);
  }

  internal static bool? ParseFlag(string? value) => value?.Trim().ToUpperInvariant() switch {
    "1" or "TRUE" or "YES" or "ON" => true,
    "0" or "FALSE" or "NO" or "OFF" => false,
    _ => null,
  };

  private static bool? ReadRegistryFlag() {
    if (!OperatingSystem.IsWindows()) {
      return null;
    }

    try {
      using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath);
      return key?.GetValue(RegistryValueName) switch {
        int dword => dword != 0,
        string text => ParseFlag(text),
        _ => null,
      };
#pragma warning disable CA1031 // An unreadable key just means "not set".
    } catch (Exception) {
#pragma warning restore CA1031
      return null;
    }
  }
}
