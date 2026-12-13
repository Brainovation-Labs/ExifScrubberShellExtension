using ExifScrubber.Core.Application;
using ExifScrubber.Core.Diagnostics;

namespace ExifScrubber.Core.Tests;

public sealed class MetadataRemoverTests : IDisposable {
  private readonly string _directory = Directory.CreateTempSubdirectory("exifscrub-tests").FullName;
  private readonly MetadataRemover _remover = MetadataRemover.CreateDefault();

  public void Dispose() => Directory.Delete(_directory, recursive: true);

  [Fact]
  public void Remove_rewrites_file_and_reports_kinds() {
    string path = Write("photo.jpg", ImageBuilders.Jpeg());

    RemovalResult result = _remover.Remove(path);

    Assert.Equal(RemovalOutcome.Removed, result.Outcome);
    Assert.Equal(MetadataKinds.All, result.Removed);
    Assert.Equal(MetadataKinds.None, _remover.Probe(path));
    Assert.Single(Directory.GetFiles(_directory)); // no temp file left behind
  }

  [Fact]
  public void Remove_reports_unsupported_and_clean_files() {
    Assert.Equal(RemovalOutcome.UnsupportedFormat, _remover.Remove(Write("a.txt", "hello"u8.ToArray())).Outcome);
    Assert.Equal(RemovalOutcome.NoMetadata, _remover.Remove(Write("b.jpg", ImageBuilders.Jpeg(false, false, false))).Outcome);
  }

  [Fact]
  public void Remove_fails_without_changing_corrupt_file() {
    byte[] corrupt = [.. ImageBuilders.Jpeg()[..40], 0x00, 0x00];
    string path = Write("broken.jpg", corrupt);

    RemovalResult result = _remover.Remove(path);

    Assert.Equal(RemovalOutcome.Failed, result.Outcome);
    Assert.NotNull(result.Exception); // kept for the log
    Assert.Equal(corrupt, File.ReadAllBytes(path));
    Assert.Single(Directory.GetFiles(_directory));
  }

  [Fact]
  public void Remove_fails_on_read_only_file() {
    string path = Write("ro.png", ImageBuilders.Png());
    File.SetAttributes(path, FileAttributes.ReadOnly);
    try {
      Assert.Equal(RemovalOutcome.Failed, _remover.Remove(path).Outcome);
    } finally {
      File.SetAttributes(path, FileAttributes.Normal);
    }
  }

  [Fact]
  public void Probe_never_throws_for_missing_file() =>
      Assert.Equal(MetadataKinds.None, _remover.Probe(Path.Combine(_directory, "missing.jpg")));

  private string Write(string name, byte[] content) {
    string path = Path.Combine(_directory, name);
    File.WriteAllBytes(path, content);
    return path;
  }
}

public class RemoveMetadataWorkflowTests {
  [Fact]
  public void Declining_confirmation_changes_nothing() {
    FakeRemover remover = new();
    FakeInteraction ui = new(confirm: false);

    IReadOnlyList<RemovalResult> results = new RemoveMetadataWorkflow(remover, ui).Run(["a.jpg"]);

    Assert.Empty(results);
    Assert.Empty(remover.Removed);
    Assert.Equal(1, ui.ConfirmCount);
  }

  [Fact]
  public void Accepting_processes_files_and_reports_failures() {
    FakeRemover remover = new() { FailingPath = "bad.jpg" };
    FakeInteraction ui = new(confirm: true);

    IReadOnlyList<RemovalResult> results = new RemoveMetadataWorkflow(remover, ui).Run(["a.jpg", "bad.jpg"]);

    Assert.Equal(2, results.Count);
    Assert.Equal(["a.jpg", "bad.jpg"], remover.Removed);
    Assert.Equal("bad.jpg", Assert.Single(ui.ReportedFailures).Path);
  }

  [Fact]
  public void A_throwing_remover_fails_that_file_and_the_batch_continues() {
    FakeRemover remover = new() { ThrowingPath = "explodes.jpg" };
    FakeInteraction ui = new(confirm: true);
    ListLogger log = new();

    IReadOnlyList<RemovalResult> results = new RemoveMetadataWorkflow(remover, ui, log).Run(["explodes.jpg", "b.jpg"]);

    Assert.Equal([RemovalOutcome.Failed, RemovalOutcome.Removed], results.Select(r => r.Outcome));
    Assert.IsType<InvalidOperationException>(results[0].Exception);
    Assert.Equal("explodes.jpg", Assert.Single(ui.ReportedFailures).Path);
    (LogLevel Level, string Message, Exception? Exception) error = Assert.Single(log.Entries, e => e.Level == LogLevel.Error);
    Assert.Same(results[0].Exception, error.Exception);
  }

  [Fact]
  public void Workflow_logs_confirmation_outcomes_and_summary() {
    ListLogger log = new();

    new RemoveMetadataWorkflow(new FakeRemover(), new FakeInteraction(true), log).Run(["a.jpg"]);

    Assert.Contains(log.Entries, e => e.Message.StartsWith("User confirmed", StringComparison.Ordinal));
    Assert.Contains(log.Entries, e => e.Message.StartsWith("Removed EXIF from a.jpg", StringComparison.Ordinal));
    Assert.Contains(log.Entries, e => e.Message.Contains("1 cleaned, 0 skipped, 0 failed", StringComparison.Ordinal));
  }

  [Fact]
  public void Command_visibility_follows_probe_results() {
    FakeRemover remover = new() { WithMetadata = ["meta.jpg"] };
    RemoveMetadataWorkflow workflow = new(remover, new FakeInteraction(true), probeLimit: 2);

    Assert.True(workflow.HasRemovableMetadata(["clean.jpg", "meta.jpg"]));
    Assert.False(workflow.HasRemovableMetadata(["clean.jpg"]));
    Assert.True(workflow.HasRemovableMetadata(["c1.jpg", "c2.jpg", "c3.jpg"])); // over the probe limit
    Assert.False(workflow.HasRemovableMetadata([]));
  }

  [Fact]
  public void Confirmation_text_matches_specification() {
    Assert.Contains("in this file", UserMessages.Confirmation(1), StringComparison.Ordinal);
    Assert.Contains("these 3 files", UserMessages.Confirmation(3), StringComparison.Ordinal);
    Assert.EndsWith("This cannot be undone.", UserMessages.Confirmation(1), StringComparison.Ordinal);
  }

  private sealed class FakeRemover : IMetadataRemover {
    public List<string> Removed { get; } = [];
    public string[] WithMetadata { get; init; } = [];
    public string? FailingPath { get; init; }
    public string? ThrowingPath { get; init; }

    public MetadataKinds Probe(string path) => WithMetadata.Contains(path) ? MetadataKinds.Exif : MetadataKinds.None;

    public RemovalResult Remove(string path) {
      Removed.Add(path);
      if (path == ThrowingPath) {
        throw new InvalidOperationException("Simulated bug.");
      }

      return path == FailingPath
          ? new RemovalResult(path, RemovalOutcome.Failed, Error: "boom")
          : new RemovalResult(path, RemovalOutcome.Removed, MetadataKinds.Exif);
    }
  }

  private sealed class FakeInteraction(bool confirm) : IUserInteraction {
    public int ConfirmCount { get; private set; }
    public List<RemovalResult> ReportedFailures { get; } = [];

    public bool ConfirmRemoval(int fileCount) {
      ConfirmCount++;
      return confirm;
    }

    public void ReportFailures(IReadOnlyCollection<RemovalResult> failures) => ReportedFailures.AddRange(failures);

    public void ReportUnexpectedError(Exception exception) => throw new InvalidOperationException("Not expected in these tests.", exception);
  }
}
