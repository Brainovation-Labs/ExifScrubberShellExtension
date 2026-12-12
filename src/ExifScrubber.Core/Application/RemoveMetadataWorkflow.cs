namespace ExifScrubber.Core.Application;

/// <summary>
/// The "Remove EXIF/IPTC/XMP Metadata" use case, independent of how it is hosted
/// (Explorer command, command line, tests).
/// </summary>
public sealed class RemoveMetadataWorkflow
{
    /// <summary>Maximum files probed when deciding whether to show the command.</summary>
    public const int DefaultProbeLimit = 32;

    private readonly IMetadataRemover _remover;
    private readonly IUserInteraction _interaction;
    private readonly int _probeLimit;

    public RemoveMetadataWorkflow(IMetadataRemover remover, IUserInteraction interaction, int probeLimit = DefaultProbeLimit)
    {
        _remover = remover ?? throw new ArgumentNullException(nameof(remover));
        _interaction = interaction ?? throw new ArgumentNullException(nameof(interaction));
        ArgumentOutOfRangeException.ThrowIfLessThan(probeLimit, 1);
        _probeLimit = probeLimit;
    }

    /// <summary>
    /// True when at least one file has removable metadata. Large selections are only partially
    /// probed to keep the context menu fast; if the probed files have none the command is still offered.
    /// </summary>
    public bool HasRemovableMetadata(IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        for (int i = 0; i < paths.Count && i < _probeLimit; i++)
        {
            if (_remover.Probe(paths[i]) != MetadataKinds.None)
            {
                return true;
            }
        }

        return paths.Count > _probeLimit;
    }

    /// <summary>Asks for confirmation. Must be called on the thread that owns the UI.</summary>
    public bool Confirm(IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return paths.Count > 0 && _interaction.ConfirmRemoval(paths.Count);
    }

    /// <summary>Removes metadata from every file and reports any failures.</summary>
    public IReadOnlyList<RemovalResult> Process(IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var results = paths.Select(_remover.Remove).ToList();
        var failures = results.Where(r => r.IsFailure).ToList();
        if (failures.Count > 0)
        {
            _interaction.ReportFailures(failures);
        }

        return results;
    }

    /// <summary>Confirms, then processes. Returns an empty list when the user declines.</summary>
    public IReadOnlyList<RemovalResult> Run(IReadOnlyList<string> paths) => Confirm(paths) ? Process(paths) : [];
}
