using ExifScrubber.Core.Formats.Photoshop;

namespace ExifScrubber.Core.Formats.Tiff;

/// <summary>
/// Removes metadata from a TIFF in place without moving image data: metadata entries are
/// deleted from their IFD, and the values and sub-IFDs they referenced are overwritten with zeros.
/// </summary>
internal sealed class TiffMetadataScrubber
{
    private const int MaxSubIfdDepth = 4;
    private const int MaxPhotoshopBlockLength = 64 * 1024 * 1024;

    private readonly TiffDocument _document;
    private readonly HashSet<long> _erasedSubIfds = [];

    public TiffMetadataScrubber(TiffDocument document) => _document = document;

    /// <summary>Reports the metadata present without changing the document.</summary>
    public MetadataKinds Detect()
    {
        var found = MetadataKinds.None;
        foreach (TiffIfd ifd in _document.ReadIfdChain())
        {
            foreach (TiffEntry entry in ifd.Entries)
            {
                found |= entry.Tag == TiffTags.Photoshop ? ClassifyPhotoshop(entry) : TiffTags.Classify(entry.Tag);
            }
        }

        return found;
    }

    public void Scrub()
    {
        foreach (TiffIfd ifd in _document.ReadIfdChain())
        {
            ScrubIfd(ifd);
        }
    }

    private void ScrubIfd(TiffIfd ifd)
    {
        // Capture every entry's raw bytes before anything in the file is modified.
        byte[] rawEntries = _document.ReadBytes(ifd.Position + 2, ifd.Entries.Count * TiffEntry.Size);
        var kept = new List<byte[]>(ifd.Entries.Count);
        bool changed = false;

        for (int i = 0; i < ifd.Entries.Count; i++)
        {
            TiffEntry entry = ifd.Entries[i];
            byte[] raw = rawEntries.AsSpan(i * TiffEntry.Size, TiffEntry.Size).ToArray();

            if (entry.Tag == TiffTags.Photoshop)
            {
                switch (ScrubPhotoshop(entry, out uint newCount))
                {
                    case PhotoshopOutcome.Unchanged:
                        kept.Add(raw);
                        continue;
                    case PhotoshopOutcome.Shrunk:
                        _document.EncodeEntryCount(raw, newCount);
                        kept.Add(raw);
                        changed = true;
                        continue;
                    case PhotoshopOutcome.Remove:
                        Erase(entry);
                        changed = true;
                        continue;
                }
            }

            if (TiffTags.Classify(entry.Tag) != MetadataKinds.None)
            {
                Erase(entry);
                changed = true;
            }
            else
            {
                kept.Add(raw);
            }
        }

        if (changed)
        {
            RewriteIfd(ifd, kept);
        }
    }

    private void RewriteIfd(TiffIfd ifd, List<byte[]> kept)
    {
        long position = ifd.Position;
        _document.WriteUInt16(position, (ushort)kept.Count);
        position += 2;
        foreach (byte[] raw in kept)
        {
            _document.WriteBytes(position, raw);
            position += TiffEntry.Size;
        }

        _document.WriteUInt32(position, ifd.NextIfdOffset);
        _document.Zero(position + 4, (ifd.Entries.Count - kept.Count) * (long)TiffEntry.Size);
    }

    /// <summary>Erases an entry's out-of-line value and, for pointers, the whole sub-IFD.</summary>
    private void Erase(in TiffEntry entry)
    {
        if (TiffTags.IsSubIfdPointer(entry))
        {
            EraseSubIfd(entry.ValueField, depth: 0);
        }

        if (!entry.IsInline)
        {
            _document.Zero(entry.DataOffset, entry.DataLength);
        }
    }

    private void EraseSubIfd(long offset, int depth)
    {
        if (depth > MaxSubIfdDepth || !_document.IsValidIfdOffset(offset) || !_erasedSubIfds.Add(offset))
        {
            return;
        }

        TiffIfd ifd;
        try
        {
            ifd = _document.ReadIfd(offset);
        }
        catch (InvalidDataException)
        {
            return; // A corrupt sub-IFD: the pointer to it is still removed.
        }

        foreach (TiffEntry entry in ifd.Entries)
        {
            if (TiffTags.IsSubIfdPointer(entry))
            {
                EraseSubIfd(entry.ValueField, depth + 1);
            }

            if (!entry.IsInline)
            {
                _document.Zero(entry.DataOffset, entry.DataLength);
            }
        }

        _document.Zero(ifd.Position, ifd.Length);
    }

    private MetadataKinds ClassifyPhotoshop(in TiffEntry entry) =>
        TryReadPhotoshopBlock(entry, out var block) ? block.Metadata : MetadataKinds.Iptc;

    private PhotoshopOutcome ScrubPhotoshop(in TiffEntry entry, out uint newCount)
    {
        newCount = entry.Count;
        if (!TryReadPhotoshopBlock(entry, out var block) || entry.IsInline)
        {
            return PhotoshopOutcome.Remove;
        }

        if (block.Metadata == MetadataKinds.None)
        {
            return PhotoshopOutcome.Unchanged;
        }

        byte[] remaining = block.WithoutMetadata();
        if (remaining.Length == 0)
        {
            return PhotoshopOutcome.Remove;
        }

        _document.WriteBytes(entry.DataOffset, remaining);
        _document.Zero(entry.DataOffset + remaining.Length, entry.DataLength - remaining.Length);
        newCount = (uint)remaining.Length;
        return PhotoshopOutcome.Shrunk;
    }

    private bool TryReadPhotoshopBlock(in TiffEntry entry, out PhotoshopResourceBlock block)
    {
        block = null!;
        if (entry.DataLength is <= 0 or > MaxPhotoshopBlockLength || !_document.IsValidRange(entry.DataOffset, entry.DataLength))
        {
            return false;
        }

        byte[] data = _document.ReadBytes(entry.DataOffset, (int)entry.DataLength);
        return PhotoshopResourceBlock.TryParse(data, out block);
    }

    private enum PhotoshopOutcome
    {
        Unchanged,
        Shrunk,
        Remove,
    }
}
