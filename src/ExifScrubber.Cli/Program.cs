using ExifScrubber.Cli;
using ExifScrubber.Core;
using ExifScrubber.Core.Application;
using ExifScrubber.Core.Diagnostics;

const int ExitOk = 0, ExitFailures = 1, ExitUsage = 2, ExitUnexpected = 3;

bool assumeYes = args.Any(a => a is "-y" or "--yes");
bool probeOnly = args.Any(a => a is "-p" or "--probe");
bool debug = args.Any(a => a is "-d" or "--debug");
string[] files = args.Where(a => !a.StartsWith('-')).ToArray();

if (files.Length == 0 || args.Any(a => a is "-h" or "--help" or "/?")) {
  Console.WriteLine($"""
        exifscrub - removes EXIF, IPTC and XMP metadata from JPEG, PNG, WebP and TIFF images.

        Usage: exifscrub [options] <file>...
          -p, --probe   Only report which metadata each file contains.
          -y, --yes     Do not ask for confirmation.
          -d, --debug   Debug mode: log at Debug level and print stack traces on errors.
                        Also on when {DiagnosticsSettings.EnvironmentVariable}=1 or HKCU\{DiagnosticsSettings.RegistryKeyPath}\{DiagnosticsSettings.RegistryValueName}=1.

        Logs are written to {DiagnosticsSettings.DefaultLogDirectory}.
        """);
  return files.Length == 0 ? ExitUsage : ExitOk;
}

DiagnosticsSettings settings = DiagnosticsSettings.Resolve(debug ? true : null);
FileLogger logger = new(settings, "cli");
ConsoleUserInteraction interaction = new(assumeYes, settings, logger);

try {
  MetadataRemover remover = MetadataRemover.CreateDefault(logger);

  if (probeOnly) {
    foreach (string file in files) {
      Console.WriteLine($"{file}: {remover.Probe(file).ToDisplayString()}");
    }

    return ExitOk;
  }

  RemoveMetadataWorkflow workflow = new(remover, interaction, logger);
  IReadOnlyList<RemovalResult> results = workflow.Run(files);
  foreach (RemovalResult result in results.Where(r => !r.IsFailure)) {
    string detail = result.Outcome == RemovalOutcome.Removed ? $"removed {result.Removed.ToDisplayString()}" : result.Outcome.ToString();
    Console.WriteLine($"{result.Path}: {detail}");
  }

  return results.Any(r => r.IsFailure) ? ExitFailures : ExitOk;
#pragma warning disable CA1031 // Top level: log, explain and exit with a distinct code instead of an unhandled-exception dump.
} catch (Exception ex) {
#pragma warning restore CA1031
  logger.Error("Unexpected failure in exifscrub.", ex);
  interaction.ReportUnexpectedError(ex);
  return ExitUnexpected;
}
