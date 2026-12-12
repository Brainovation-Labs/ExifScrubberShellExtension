using ExifScrubber.Core;
using ExifScrubber.Core.Application;
using ExifScrubber.ShellExtension.Commands;
using ExifScrubber.ShellExtension.UI;

namespace ExifScrubber.ShellExtension.ComServer;

/// <summary>Composition root: the only place the shell extension's object graph is wired together.</summary>
internal static class CompositionRoot
{
    // The remover and its handlers are stateless, so one instance serves every command object.
    private static readonly Lazy<IMetadataRemover> Remover = new(MetadataRemover.CreateDefault);

    public static object CreateExplorerCommand()
    {
        var workflow = new RemoveMetadataWorkflow(Remover.Value, new MessageBoxUserInteraction());
        string? iconPath = ModuleInfo.Directory is { } directory ? Path.Combine(directory, ShellExtensionIdentity.IconFileName) : null;
        return new RemoveMetadataCommand(workflow, iconPath is not null && File.Exists(iconPath) ? iconPath : null);
    }
}
