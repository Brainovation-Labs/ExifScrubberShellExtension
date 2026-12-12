using ExifScrubber.Core.Application;

namespace ExifScrubber.Core.Tests;

public sealed class MetadataRemoverTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("exifscrub-tests").FullName;
    private readonly MetadataRemover _remover = MetadataRemover.CreateDefault();

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Remove_rewrites_file_and_reports_kinds()
    {
        string path = Write("photo.jpg", ImageBuilders.Jpeg());

        RemovalResult result = _remover.Remove(path);

        Assert.Equal(RemovalOutcome.Removed, result.Outcome);
        Assert.Equal(MetadataKinds.All, result.Removed);
        Assert.Equal(MetadataKinds.None, _remover.Probe(path));
        Assert.Single(Directory.GetFiles(_directory)); // no temp file left behind
    }

    [Fact]
    public void Remove_reports_unsupported_and_clean_files()
    {
        Assert.Equal(RemovalOutcome.UnsupportedFormat, _remover.Remove(Write("a.txt", "hello"u8.ToArray())).Outcome);
        Assert.Equal(RemovalOutcome.NoMetadata, _remover.Remove(Write("b.jpg", ImageBuilders.Jpeg(false, false, false))).Outcome);
    }

    [Fact]
    public void Remove_fails_without_changing_corrupt_file()
    {
        byte[] corrupt = [.. ImageBuilders.Jpeg()[..40], 0x00, 0x00];
        string path = Write("broken.jpg", corrupt);

        RemovalResult result = _remover.Remove(path);

        Assert.Equal(RemovalOutcome.Failed, result.Outcome);
        Assert.Equal(corrupt, File.ReadAllBytes(path));
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Fact]
    public void Remove_fails_on_read_only_file()
    {
        string path = Write("ro.png", ImageBuilders.Png());
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try
        {
            Assert.Equal(RemovalOutcome.Failed, _remover.Remove(path).Outcome);
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    [Fact]
    public void Probe_never_throws_for_missing_file() =>
        Assert.Equal(MetadataKinds.None, _remover.Probe(Path.Combine(_directory, "missing.jpg")));

    private string Write(string name, byte[] content)
    {
        string path = Path.Combine(_directory, name);
        File.WriteAllBytes(path, content);
        return path;
    }
}

public class RemoveMetadataWorkflowTests
{
    [Fact]
    public void Declining_confirmation_changes_nothing()
    {
        var remover = new FakeRemover();
        var ui = new FakeInteraction(confirm: false);

        var results = new RemoveMetadataWorkflow(remover, ui).Run(["a.jpg"]);

        Assert.Empty(results);
        Assert.Empty(remover.Removed);
        Assert.Equal(1, ui.ConfirmCount);
    }

    [Fact]
    public void Accepting_processes_files_and_reports_failures()
    {
        var remover = new FakeRemover { FailingPath = "bad.jpg" };
        var ui = new FakeInteraction(confirm: true);

        var results = new RemoveMetadataWorkflow(remover, ui).Run(["a.jpg", "bad.jpg"]);

        Assert.Equal(2, results.Count);
        Assert.Equal(["a.jpg", "bad.jpg"], remover.Removed);
        Assert.Equal("bad.jpg", Assert.Single(ui.ReportedFailures).Path);
    }

    [Fact]
    public void Command_visibility_follows_probe_results()
    {
        var remover = new FakeRemover { WithMetadata = ["meta.jpg"] };
        var workflow = new RemoveMetadataWorkflow(remover, new FakeInteraction(true), probeLimit: 2);

        Assert.True(workflow.HasRemovableMetadata(["clean.jpg", "meta.jpg"]));
        Assert.False(workflow.HasRemovableMetadata(["clean.jpg"]));
        Assert.True(workflow.HasRemovableMetadata(["c1.jpg", "c2.jpg", "c3.jpg"])); // over the probe limit
        Assert.False(workflow.HasRemovableMetadata([]));
    }

    [Fact]
    public void Confirmation_text_matches_specification()
    {
        Assert.Contains("in this file", UserMessages.Confirmation(1), StringComparison.Ordinal);
        Assert.Contains("these 3 files", UserMessages.Confirmation(3), StringComparison.Ordinal);
        Assert.EndsWith("This cannot be undone.", UserMessages.Confirmation(1), StringComparison.Ordinal);
    }

    private sealed class FakeRemover : IMetadataRemover
    {
        public List<string> Removed { get; } = [];
        public string[] WithMetadata { get; init; } = [];
        public string? FailingPath { get; init; }

        public MetadataKinds Probe(string path) => WithMetadata.Contains(path) ? MetadataKinds.Exif : MetadataKinds.None;

        public RemovalResult Remove(string path)
        {
            Removed.Add(path);
            return path == FailingPath
                ? new RemovalResult(path, RemovalOutcome.Failed, Error: "boom")
                : new RemovalResult(path, RemovalOutcome.Removed, MetadataKinds.Exif);
        }
    }

    private sealed class FakeInteraction(bool confirm) : IUserInteraction
    {
        public int ConfirmCount { get; private set; }
        public List<RemovalResult> ReportedFailures { get; } = [];

        public bool ConfirmRemoval(int fileCount)
        {
            ConfirmCount++;
            return confirm;
        }

        public void ReportFailures(IReadOnlyCollection<RemovalResult> failures) => ReportedFailures.AddRange(failures);
    }
}
