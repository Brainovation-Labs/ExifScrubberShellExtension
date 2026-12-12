using System.Text;

namespace ExifScrubber.Core.Application;

/// <summary>Every user facing string, kept in one place so the shell extension and the CLI stay consistent.</summary>
public static class UserMessages
{
    public const string CommandTitle = "Remove EXIF/IPTC/XMP Metadata";

    public const string CommandToolTip = "Permanently removes EXIF, IPTC and XMP metadata from the selected image files.";

    public static string Confirmation(int fileCount) => fileCount == 1
        ? "This will strip all EXIF, IPTC, or XMP metadata in this file. Are you sure you want to proceed? This cannot be undone."
        : $"This will strip all EXIF, IPTC, or XMP metadata in these {fileCount} files. Are you sure you want to proceed? This cannot be undone.";

    public static string Failures(IReadOnlyCollection<RemovalResult> failures, int maxListed = 10)
    {
        ArgumentNullException.ThrowIfNull(failures);

        var text = new StringBuilder();
        text.Append("Metadata could not be removed from ")
            .Append(failures.Count == 1 ? "1 file" : $"{failures.Count} files")
            .AppendLine(". Those files were not changed.")
            .AppendLine();

        foreach (var failure in failures.Take(maxListed))
        {
            text.Append(Path.GetFileName(failure.Path)).Append(": ").AppendLine(failure.Error);
        }

        if (failures.Count > maxListed)
        {
            text.Append("...and ").Append(failures.Count - maxListed).AppendLine(" more.");
        }

        return text.ToString();
    }
}
