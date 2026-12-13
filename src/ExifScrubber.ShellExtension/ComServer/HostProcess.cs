namespace ExifScrubber.ShellExtension.ComServer;

/// <summary>Facts about the process the shell extension has been loaded into.</summary>
internal static class HostProcess {
  /// <summary>
  /// True when running in dllhost.exe, the COM surrogate the Windows 11 sparse package uses. A surrogate exits
  /// as soon as its last object is released, so work started by a command must finish before Invoke returns.
  /// False inside explorer.exe (the Windows 10 registration), which lives on regardless.
  /// </summary>
  public static bool IsComSurrogate { get; } = string.Equals(
      Path.GetFileNameWithoutExtension(Environment.ProcessPath), "dllhost", StringComparison.OrdinalIgnoreCase);
}
