using System.Text;

namespace ExifScrubber.Core.Application;

/// <summary>
/// What to tell the user when something fails, split into parts so a dialog can give each its own control
/// (the log path in a field you can copy from, the stack trace in a scrolling box) while the console prints
/// them as one block of text.
/// </summary>
/// <param name="Summary">The plain-language explanation. Always shown.</param>
/// <param name="LogFile">The log the details were written to, or null when there is no log.</param>
/// <param name="Details">Exception and stack trace, present only in debug mode.</param>
public sealed record ErrorReport(string Summary, string? LogFile, string? Details) {
  public const string LogFileCaption = "Details were written to the log:";

  public const string DetailsCaption = "Details:";

  /// <summary>The whole report as text, for the console or as a fallback when the dialog cannot be shown.</summary>
  public string ToText() {
    StringBuilder text = new(Summary.TrimEnd());
    if (LogFile is not null) {
      text.AppendLine().AppendLine().AppendLine(LogFileCaption).Append(LogFile);
    }

    if (Details is not null) {
      text.AppendLine().AppendLine().AppendLine(DetailsCaption).Append(Details.TrimEnd());
    }

    return text.AppendLine().ToString();
  }

  public override string ToString() => ToText();
}
