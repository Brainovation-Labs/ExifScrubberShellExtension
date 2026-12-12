using ExifScrubber.Core;
using ExifScrubber.Core.Application;

namespace ExifScrubber.Cli;

/// <summary>Console implementation of <see cref="IUserInteraction"/>.</summary>
internal sealed class ConsoleUserInteraction(bool assumeYes) : IUserInteraction
{
    public bool ConfirmRemoval(int fileCount)
    {
        Console.WriteLine(UserMessages.Confirmation(fileCount));
        if (assumeYes)
        {
            return true;
        }

        Console.Write("[y/N] ");
        string? answer = Console.ReadLine();
        return answer is not null && (answer.Equals("y", StringComparison.OrdinalIgnoreCase) || answer.Equals("yes", StringComparison.OrdinalIgnoreCase));
    }

    public void ReportFailures(IReadOnlyCollection<RemovalResult> failures) => Console.Error.WriteLine(UserMessages.Failures(failures, int.MaxValue));
}
