using ExifScrubber.Cli;
using ExifScrubber.Core;
using ExifScrubber.Core.Application;

const int ExitOk = 0, ExitFailures = 1, ExitUsage = 2;

bool assumeYes = args.Any(a => a is "-y" or "--yes");
bool probeOnly = args.Any(a => a is "-p" or "--probe");
string[] files = args.Where(a => !a.StartsWith('-')).ToArray();

if (files.Length == 0 || args.Any(a => a is "-h" or "--help" or "/?"))
{
    Console.WriteLine("""
        exifscrub - removes EXIF, IPTC and XMP metadata from JPEG, PNG, WebP and TIFF images.

        Usage: exifscrub [options] <file>...
          -p, --probe   Only report which metadata each file contains.
          -y, --yes     Do not ask for confirmation.
        """);
    return files.Length == 0 ? ExitUsage : ExitOk;
}

var remover = MetadataRemover.CreateDefault();

if (probeOnly)
{
    foreach (string file in files)
    {
        Console.WriteLine($"{file}: {remover.Probe(file).ToDisplayString()}");
    }

    return ExitOk;
}

var workflow = new RemoveMetadataWorkflow(remover, new ConsoleUserInteraction(assumeYes));
IReadOnlyList<RemovalResult> results = workflow.Run(files);
foreach (RemovalResult result in results.Where(r => !r.IsFailure))
{
    string detail = result.Outcome == RemovalOutcome.Removed ? $"removed {result.Removed.ToDisplayString()}" : result.Outcome.ToString();
    Console.WriteLine($"{result.Path}: {detail}");
}

return results.Any(r => r.IsFailure) ? ExitFailures : ExitOk;
