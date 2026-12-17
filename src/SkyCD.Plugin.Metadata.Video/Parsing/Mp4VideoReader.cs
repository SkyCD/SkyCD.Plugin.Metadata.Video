using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MetadataExtractor.Formats.QuickTime;
using SkyCD.Plugin.Metadata.Video.Exceptions;
using SkyCD.Plugin.Metadata.Video.Models;

namespace SkyCD.Plugin.Metadata.Video.Parsing;

/// <summary>
/// Reads an MP4 / QuickTime source by walking the atom tree. Only headers are read and payloads are skipped
/// by offset, so a two-gigabyte file costs a few kilobytes of the host's read budget — including the common
/// case where the <c>moov</c> box sits at the end.
/// </summary>
internal static class Mp4VideoReader
{
    private const int MaxDepth = 12;
    private const int MaxAtoms = 4096;
    private const int MaxMetadataKeys = 128;

    private enum MetadataField
    {
        Title,
        Description,
        Comment,
        Genre,
        Year,
        Studio,
        Publisher,
        Director,
        Language,
        Software,
        Author
    }

    public static async Task<VideoProbe> ReadAsync(
        VideoSourceReader source,
        VideoPluginOptions options,
        CancellationToken cancellationToken)
    {
        var header = await source.ReadBytesAsync(0, 12, cancellationToken).ConfigureAwait(false);
        if (header.Length < 12 || !VideoBinary.StartsWith(header, 4, "ftyp"u8))
        {
            throw new VideoMissingMp4TypeBoxException();
        }

        var state = new WalkState(options)
        {
            // The major brand separates QuickTime from ISO base media files.
            IsQuickTime = VideoBinary.StartsWith(header, 8, "qt  "u8)
        };

        await WalkAsync(source, 0, source.Length, 0, state, cancellationToken).ConfigureAwait(false);
        await ApplyMetadataExtractorAsync(source, state, options, cancellationToken).ConfigureAwait(false);

        if (!state.SawMovieHeader && state.Codec is null)
        {
            // An ftyp box alone is not a video file; a truncated or audio-only MP4 must not read as empty tags.
            throw new VideoMissingMp4MovieException();
        }

        var chapterTrackIds = new HashSet<long>(state.ChapterTrackIds);
        long totalChapters = 0;
        foreach (var trackId in chapterTrackIds)
        {
            if (state.TrackSampleCounts.TryGetValue(trackId, out var samples))
            {
                totalChapters += samples;
            }
        }

        var duration = state.MovieDurationSeconds ?? state.TrackDurationSeconds;
        var probe = new VideoProbe
        {
            Container = state.IsQuickTime ? "mov" : "mp4",
            DurationSeconds = duration,
            Width = state.Width,
            Height = state.Height,
            RotationDegrees = state.RotationDegrees,
            VideoCodec = state.Codec,
            AudioCodec = state.AudioCodec,
            FrameRate = state.FrameRate,
            Title = state.Title,
            Description = state.Description,
            Comment = state.Comment,
            Genre = state.Genre,
            Year = state.Year,
            Studio = state.Studio,
            Publisher = state.Publisher,
            Director = state.Director,
            Language = state.Language,
            Software = state.Software,
            Author = state.Author,
            ChapterCount = (int)Math.Min(totalChapters, VideoTags.MaxChapters)
        };

        foreach (var subtitleTrack in state.SubtitleTracks)
        {
            if (subtitleTrack.TrackId is { } trackId && chapterTrackIds.Contains(trackId))
            {
                continue;
            }

            probe.AddSubtitleStream(subtitleTrack.Language);
        }

        for (var i = 0; i < state.VideoStreamCount; i++)
        {
            probe.Streams.Add(new VideoStreamInfo(
                "video", state.Codec, state.FrameRate, state.Width, state.Height, null));
        }

        for (var i = 0; i < state.AudioStreamCount; i++)
        {
            probe.Streams.Add(new VideoStreamInfo("audio", state.AudioCodec, null, null, null, null));
        }

        if (duration is > 0)
        {
            probe.BitrateBps = (long)Math.Round(source.Length * 8.0 / duration.Value);
        }

        return probe;
    }

    private static async Task WalkAsync(
        VideoSourceReader source,
        long start,
        long end,
        int depth,
        WalkState state,
        CancellationToken cancellationToken)
    {
        if (depth > MaxDepth)
        {
            return;
        }

        var position = start;
        while (position + 8 <= end)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (++state.AtomsVisited > MaxAtoms)
            {
                return;
            }

            var header = await source.ReadBytesAsync(position, 8, cancellationToken).ConfigureAwait(false);
            if (header.Length < 8 || !VideoBinary.TryU32BE(header, 0, out var size32))
            {
                return;
            }

            var type = Encoding.Latin1.GetString(header, 4, 4);
            long headerLength = 8;
            long atomSize = size32;

            if (size32 == 1)
            {
                var largesize = await source.ReadBytesAsync(position + 8, 8, cancellationToken).ConfigureAwait(false);
                if (!VideoBinary.TryU64BE(largesize, 0, out var size64))
                {
                    return;
                }

                atomSize = (long)size64;
                headerLength = 16;
            }
            else if (size32 == 0)
            {
                // A zero size means the atom runs to the end of its parent.
                atomSize = end - position;
            }

            if (atomSize < headerLength || position + atomSize > end)
            {
                return;
            }

            var payloadStart = position + headerLength;
            var payloadEnd = position + atomSize;

            await VisitAsync(source, type, payloadStart, payloadEnd, depth, state, cancellationToken)
                .ConfigureAwait(false);

            position = payloadEnd;
        }
    }

    private static async Task VisitAsync(
        VideoSourceReader source,
        string type,
        long payloadStart,
        long payloadEnd,
        int depth,
        WalkState state,
        CancellationToken cancellationToken)
    {
        switch (type)
        {
            case "moov":
                state.MoovStart ??= payloadStart;
                state.MoovEnd = payloadEnd;
                await WalkAsync(source, payloadStart, payloadEnd, depth + 1, state, cancellationToken)
                    .ConfigureAwait(false);
                return;

            case "trak":
            case "mdia":
            case "minf":
            case "stbl":
            case "udta":
            case "edts":
            case "tref":
                if (type == "trak")
                {
                    state.BeginTrack();
                }

                await WalkAsync(source, payloadStart, payloadEnd, depth + 1, state, cancellationToken)
                    .ConfigureAwait(false);
                return;

            case "meta":
                // A full box: four bytes of version and flags precede its children.
                await WalkAsync(source, payloadStart + 4, payloadEnd, depth + 1, state, cancellationToken)
                    .ConfigureAwait(false);
                return;

            case "keys":
                await ReadKeysAsync(source, payloadStart, payloadEnd, state, cancellationToken).ConfigureAwait(false);
                return;

            case "ilst":
                await ReadItemListAsync(source, payloadStart, payloadEnd, state, cancellationToken).ConfigureAwait(false);
                return;

            case "tkhd":
                await ReadTrackHeaderAsync(source, payloadStart, payloadEnd, state, cancellationToken).ConfigureAwait(false);
                return;

            case "mdhd":
                await ReadMediaHeaderAsync(source, payloadStart, state, cancellationToken).ConfigureAwait(false);
                return;

            case "hdlr":
                await ReadHandlerAsync(source, payloadStart, state, cancellationToken).ConfigureAwait(false);
                return;

            case "stsd":
                await ReadSampleDescriptionAsync(source, payloadStart, payloadEnd, state, cancellationToken)
                    .ConfigureAwait(false);
                return;

            case "stts":
                await ReadTimeToSampleAsync(source, payloadStart, state, cancellationToken).ConfigureAwait(false);
                return;

            case "stsz":
                await ReadSampleSizesAsync(source, payloadStart, state, cancellationToken).ConfigureAwait(false);
                return;

            case "chap":
                await ReadChapterReferenceAsync(source, payloadStart, payloadEnd, state, cancellationToken)
                    .ConfigureAwait(false);
                return;
        }

        if (TryMapMetadataKey(type, out var field))
        {
            await ReadMetadataItemAsync(source, type, payloadStart, payloadEnd, field, state,
                cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Reads the movie box with MetadataExtractor and maps the movie header and the first video-sized
    /// track header onto the probe. Dimensions and rotation come from the track header; the matrix is
    /// the authoritative source and width and height are stored unrotated, matching the old hand reader.
    /// MetadataExtractor reports rotation counter-clockwise, so it is converted to the clockwise
    /// convention this probe publishes; only axis-aligned rotations are recognized and anything else
    /// (including a missing value) reads as upright rather than guessed at.
    /// </summary>
    private static async Task ApplyMetadataExtractorAsync(
        VideoSourceReader source,
        WalkState state,
        VideoPluginOptions options,
        CancellationToken cancellationToken)
    {
        if (state.MoovStart is not { } moovStart || state.MoovEnd is not { } moovEnd)
        {
            return;
        }

        var moovLength = moovEnd - moovStart;
        if (moovLength <= 0 || moovLength > options.HeaderScanBytes)
        {
            return;
        }

        // MetadataExtractor parses whole boxes, so reattach the 8-byte moov header that the walk
        // consumed. Only 32-bit sizes are reattached; a 64-bit moov box is pathological enough to
        // skip rather than misread.
        var header = await source.ReadBytesAsync(moovStart - 8, 8, cancellationToken).ConfigureAwait(false);
        if (header.Length < 8 ||
            !VideoBinary.TryU32BE(header, 0, out var boxSize) ||
            boxSize != (uint)moovLength + 8 ||
            !VideoBinary.StartsWith(header, 4, "moov"u8))
        {
            return;
        }

        var payload = await source.ReadBytesAsync(moovStart, (int)moovLength, cancellationToken).ConfigureAwait(false);
        if (payload.Length != moovLength)
        {
            return;
        }

        var moov = new byte[moovLength + 8];
        header.CopyTo(moov, 0);
        payload.CopyTo(moov, 8);

        IReadOnlyList<MetadataExtractor.Directory> directories;
        try
        {
            directories = QuickTimeMetadataReader.ReadMetadata(new MemoryStream(moov));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return;
        }

        var trackDirectories = directories.OfType<QuickTimeTrackHeaderDirectory>().ToList();
        foreach (var directory in directories)
        {
            if (directory is QuickTimeMovieHeaderDirectory movie &&
                VideoBinary.TryToDuration(movie.GetObject(QuickTimeMovieHeaderDirectory.TagDuration), out var duration))
            {
                state.SawMovieHeader = true;
                state.MovieDurationSeconds ??= duration.TotalSeconds;
            }
        }

        // Track handlers are walked in document order, the same order MetadataExtractor reports
        // its track headers, so the handler at an index identifies the track at that index. A
        // count mismatch means a malformed box the two readers disagreed on; fall back to the
        // first video-sized track instead of guessing.
        var aligned = trackDirectories.Count == state.TrakHandlers.Count;
        for (var index = 0; index < trackDirectories.Count; index++)
        {
            var track = trackDirectories[index];
            if (aligned)
            {
                if (!string.Equals(state.TrakHandlers[index], "vide", StringComparison.Ordinal))
                {
                    continue;
                }
            }
            else if (!(VideoBinary.TryToInt(track.GetObject(QuickTimeTrackHeaderDirectory.TagWidth), out var fallbackWidth) &&
                         VideoBinary.TryToInt(track.GetObject(QuickTimeTrackHeaderDirectory.TagHeight), out var fallbackHeight) &&
                         fallbackWidth > 0 && fallbackHeight > 0))
            {
                continue;
            }

            if (!VideoBinary.TryToInt(track.GetObject(QuickTimeTrackHeaderDirectory.TagWidth), out var width) ||
                !VideoBinary.TryToInt(track.GetObject(QuickTimeTrackHeaderDirectory.TagHeight), out var height) ||
                width <= 0 || height <= 0)
            {
                continue;
            }

            state.Width ??= width;
            state.Height ??= height;
            state.RotationDegrees ??= MapCounterClockwiseRotation(track.GetObject(QuickTimeTrackHeaderDirectory.TagRotation));
            break;
        }
    }

    /// <summary>
    /// Converts MetadataExtractor's counter-clockwise track rotation to the clockwise degrees published
    /// by this probe. Only axis-aligned rotations are recognized; anything else reads as upright.
    /// </summary>
    internal static int MapCounterClockwiseRotation(object? counterClockwiseDegrees)
    {
        if (!VideoBinary.TryToDouble(counterClockwiseDegrees, out var degrees))
        {
            return 0;
        }

        var normalized = ((360 - (degrees % 360)) % 360 + 360) % 360;
        var snapped = (int)Math.Round(normalized, MidpointRounding.AwayFromZero);
        return snapped is 0 or 90 or 180 or 270 ? snapped : 0;
    }

    private static async Task ReadMediaHeaderAsync(
        VideoSourceReader source,
        long payloadStart,
        WalkState state,
        CancellationToken cancellationToken)
    {
        var payload = await source.ReadBytesAsync(payloadStart, 34, cancellationToken).ConfigureAwait(false);
        if (payload.Length < 20)
        {
            return;
        }

        var version = payload[0];
        uint timescale;
        ulong duration;
        int languageOffset;

        if (version == 1)
        {
            if (!VideoBinary.TryU32BE(payload, 20, out timescale) ||
                !VideoBinary.TryU64BE(payload, 24, out duration))
            {
                return;
            }

            languageOffset = 32;
        }
        else
        {
            if (!VideoBinary.TryU32BE(payload, 12, out timescale) ||
                !VideoBinary.TryU32BE(payload, 16, out var duration32))
            {
                return;
            }

            duration = duration32;
            languageOffset = 20;
        }

        if (payload.Length >= languageOffset + 2 &&
            VideoBinary.TryU16BE(payload, languageOffset, out var packedLanguage))
        {
            state.CurrentTrackLanguage = DecodeLanguage(packedLanguage);
        }

        state.TrackTimescale = timescale;
        if (timescale > 0 && duration > 0 && state.TrackDurationSeconds is null)
        {
            state.TrackDurationSeconds = (double)duration / timescale;
        }
    }

    private static async Task ReadHandlerAsync(
        VideoSourceReader source,
        long payloadStart,
        WalkState state,
        CancellationToken cancellationToken)
    {
        // hdlr: version and flags (4), pre-defined (4), handler type (4).
        var payload = await source.ReadBytesAsync(payloadStart + 8, 4, cancellationToken).ConfigureAwait(false);
        if (payload.Length < 4)
        {
            return;
        }

        state.Handler = Encoding.ASCII.GetString(payload, 0, 4);
        state.TrakHandlers.Add(state.Handler);
        if (state.Handler == "vide")
        {
            state.IsVideoTrack = true;
            state.VideoStreamCount++;
            state.VideoTrackId ??= state.CurrentTrackId;
        }
        else if (state.Handler == "soun")
        {
            state.IsAudioTrack = true;
            state.AudioStreamCount++;
        }
        else if (state.Handler is "sbtl" or "subt" or "text")
        {
            if (state.SubtitleTracks.Count < VideoTags.MaxSubtitleStreams * 2)
            {
                state.SubtitleTracks.Add((state.CurrentTrackId, state.CurrentTrackLanguage));
            }
        }
    }

    private static async Task ReadSampleDescriptionAsync(
        VideoSourceReader source,
        long payloadStart,
        long payloadEnd,
        WalkState state,
        CancellationToken cancellationToken)
    {
        var counts = await source.ReadBytesAsync(payloadStart, 8, cancellationToken).ConfigureAwait(false);
        if (counts.Length < 8 || !VideoBinary.TryU32BE(counts, 4, out var entryCount) || entryCount == 0)
        {
            return;
        }

        var entryStart = payloadStart + 8;

        // A minimal audio sample entry is 36 bytes and a visual one is 86, so read what is actually there
        // rather than demanding the longest form from every track.
        var available = (int)Math.Min(40, payloadEnd - entryStart);
        if (available < 36)
        {
            return;
        }

        var entry = await source.ReadBytesAsync(entryStart, available, cancellationToken).ConfigureAwait(false);
        if (entry.Length < 36)
        {
            return;
        }

        var fourCc = Encoding.ASCII.GetString(entry, 4, 4);

        if (state.IsVideoTrack && state.Codec is null)
        {
            state.Codec = ResolveVideoCodec(fourCc);

            // Visual sample entry: width and height are 16-bit fields after 24 bytes of fixed header.
            if (VideoBinary.TryU16BE(entry, 32, out var width) &&
                VideoBinary.TryU16BE(entry, 34, out var height) &&
                width > 0 && height > 0)
            {
                state.Width ??= width;
                state.Height ??= height;
            }
        }
        else if (state.IsAudioTrack && state.AudioCodec is null)
        {
            state.AudioCodec = ResolveAudioCodec(fourCc);
        }
    }

    /// <summary>
    /// Reads the first time-to-sample entry, which gives the frame delta in the track's timescale and
    /// therefore the frame rate for constant-rate video.
    /// </summary>
    private static async Task ReadTimeToSampleAsync(
        VideoSourceReader source,
        long payloadStart,
        WalkState state,
        CancellationToken cancellationToken)
    {
        if (!state.IsVideoTrack || state.FrameRate is not null || state.TrackTimescale == 0)
        {
            return;
        }

        // stts: version and flags (4), entry count (4), then sample count and sample delta pairs.
        var payload = await source.ReadBytesAsync(payloadStart, 16, cancellationToken).ConfigureAwait(false);
        if (payload.Length < 16 || !VideoBinary.TryU32BE(payload, 12, out var sampleDelta) || sampleDelta == 0)
        {
            return;
        }

        state.FrameRate = Math.Round(state.TrackTimescale / (double)sampleDelta, 3);
    }

    private static async Task ReadKeysAsync(
        VideoSourceReader source,
        long payloadStart,
        long payloadEnd,
        WalkState state,
        CancellationToken cancellationToken)
    {
        var header = await source.ReadBytesAsync(payloadStart, 8, cancellationToken).ConfigureAwait(false);
        if (header.Length < 8 || !VideoBinary.TryU32BE(header, 4, out var entryCount) || entryCount == 0)
        {
            return;
        }

        state.MetadataKeys.Clear();
        var position = payloadStart + 8;
        var limit = Math.Min(entryCount, (uint)MaxMetadataKeys);
        for (var index = 0; index < limit && position + 8 <= payloadEnd; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entryHeader = await source.ReadBytesAsync(position, 8, cancellationToken).ConfigureAwait(false);
            if (entryHeader.Length < 8 || !VideoBinary.TryU32BE(entryHeader, 0, out var entrySize) || entrySize < 8 ||
                entrySize > VideoTags.MaxTextLength + 8 || position + entrySize > payloadEnd)
            {
                return;
            }

            var keyLength = (int)Math.Min(entrySize - 8, (uint)VideoTags.MaxTextLength);
            var keyBytes = await source.ReadBytesAsync(position + 8, keyLength, cancellationToken).ConfigureAwait(false);
            var key = VideoTags.Clean(Encoding.UTF8.GetString(keyBytes));
            if (key is not null)
            {
                state.MetadataKeys.Add(key);
            }
            else
            {
                state.MetadataKeys.Add(string.Empty);
            }

            position += entrySize;
        }
    }

    private static async Task ReadTrackHeaderAsync(
        VideoSourceReader source,
        long payloadStart,
        long payloadEnd,
        WalkState state,
        CancellationToken cancellationToken)
    {
        var length = (int)Math.Min(40, payloadEnd - payloadStart);
        if (length < 16)
        {
            return;
        }

        var payload = await source.ReadBytesAsync(payloadStart, length, cancellationToken).ConfigureAwait(false);
        if (payload.Length < 16)
        {
            return;
        }

        var trackIdOffset = payload[0] == 1 ? 20 : 12;
        if (payload.Length >= trackIdOffset + 4 &&
            VideoBinary.TryU32BE(payload, trackIdOffset, out var trackId) && trackId > 0)
        {
            state.CurrentTrackId = trackId;
        }
    }

    private static async Task ReadSampleSizesAsync(
        VideoSourceReader source,
        long payloadStart,
        WalkState state,
        CancellationToken cancellationToken)
    {
        var payload = await source.ReadBytesAsync(payloadStart, 12, cancellationToken).ConfigureAwait(false);
        if (payload.Length < 12 || state.CurrentTrackId is not { } trackId ||
            !VideoBinary.TryU32BE(payload, 8, out var sampleCount))
        {
            return;
        }

        state.TrackSampleCounts[trackId] = sampleCount;
    }

    private static async Task ReadChapterReferenceAsync(
        VideoSourceReader source,
        long payloadStart,
        long payloadEnd,
        WalkState state,
        CancellationToken cancellationToken)
    {
        var count = (int)Math.Min((payloadEnd - payloadStart) / 4, 16);
        if (count <= 0)
        {
            return;
        }

        var payload = await source.ReadBytesAsync(payloadStart, count * 4, cancellationToken).ConfigureAwait(false);
        for (var index = 0; index + 4 <= payload.Length; index += 4)
        {
            if (VideoBinary.TryU32BE(payload, index, out var trackId) && trackId > 0)
            {
                state.ChapterTrackIds.Add(trackId);
            }
        }
    }

    private static async Task ReadItemListAsync(
        VideoSourceReader source,
        long start,
        long end,
        WalkState state,
        CancellationToken cancellationToken)
    {
        var position = start;
        var itemIndex = 0;
        while (position + 8 <= end)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (++state.AtomsVisited > MaxAtoms)
            {
                return;
            }

            var header = await source.ReadBytesAsync(position, 8, cancellationToken).ConfigureAwait(false);
            if (header.Length < 8 || !VideoBinary.TryU32BE(header, 0, out var size32) || size32 < 8 ||
                position + size32 > end)
            {
                return;
            }

            itemIndex++;
            var key = ResolveItemKey(header.AsSpan(4, 4), itemIndex, state);
            if (key is not null && TryMapMetadataKey(key, out var field))
            {
                await ReadMetadataItemAsync(source, key, position + 8, position + size32, field, state,
                    cancellationToken).ConfigureAwait(false);
            }

            position += size32;
        }
    }

    private static string? ResolveItemKey(ReadOnlySpan<byte> typeBytes, int itemIndex, WalkState state)
    {
        if (typeBytes[0] == 0xA9)
        {
            return Encoding.Latin1.GetString(typeBytes);
        }

        var ascii = true;
        foreach (var value in typeBytes)
        {
            if (value is < 0x20 or > 0x7E)
            {
                ascii = false;
                break;
            }
        }

        if (ascii)
        {
            return Encoding.ASCII.GetString(typeBytes);
        }

        if (VideoBinary.TryU32BE(typeBytes, 0, out var keyIndex) && keyIndex > 0 &&
            keyIndex <= state.MetadataKeys.Count)
        {
            return state.MetadataKeys[(int)keyIndex - 1];
        }

        return null;
    }

    private static async Task ReadMetadataItemAsync(
        VideoSourceReader source,
        string key,
        long payloadStart,
        long payloadEnd,
        MetadataField field,
        WalkState state,
        CancellationToken cancellationToken)
    {
        if (field == MetadataField.Title && state.Title is not null ||
            field == MetadataField.Description && state.Description is not null ||
            field == MetadataField.Comment && state.Comment is not null ||
            field == MetadataField.Genre && state.Genre is not null ||
            field == MetadataField.Year && state.Year is not null ||
            field == MetadataField.Studio && state.Studio is not null ||
            field == MetadataField.Publisher && state.Publisher is not null ||
            field == MetadataField.Director && state.Director is not null ||
            field == MetadataField.Language && state.Language is not null ||
            field == MetadataField.Software && state.Software is not null ||
            field == MetadataField.Author && state.Author is not null)
        {
            return;
        }

        if (payloadEnd - payloadStart < 16)
        {
            return;
        }

        var header = await source.ReadBytesAsync(payloadStart, 8, cancellationToken).ConfigureAwait(false);
        if (header.Length < 8 || !VideoBinary.TryU32BE(header, 0, out var dataSize) ||
            !VideoBinary.StartsWith(header, 4, "data"u8) || dataSize < 16 || payloadStart + dataSize > payloadEnd)
        {
            return;
        }

        var typeBytes = await source.ReadBytesAsync(payloadStart + 8, 4, cancellationToken).ConfigureAwait(false);
        if (typeBytes.Length < 4 || !VideoBinary.TryU32BE(typeBytes, 0, out var dataType))
        {
            return;
        }

        var available = (int)Math.Min(dataSize - 16, (uint)(VideoTags.MaxTextLength * 4));
        if (available <= 0)
        {
            return;
        }

        var value = await source.ReadBytesAsync(payloadStart + 16, available, cancellationToken).ConfigureAwait(false);
        if (value.Length == 0)
        {
            return;
        }

        var text = dataType == 2
            ? Encoding.BigEndianUnicode.GetString(value)
            : Encoding.UTF8.GetString(value);
        ApplyMetadataValue(state, key, field, VideoTags.Clean(text));
    }

    private static void ApplyMetadataValue(WalkState state, string key, MetadataField field, string? value)
    {
        if (value is null)
        {
            return;
        }

        switch (field)
        {
            case MetadataField.Title:
                state.Title = value;
                break;
            case MetadataField.Description:
                state.Description = value;
                break;
            case MetadataField.Comment:
                state.Comment = value;
                break;
            case MetadataField.Genre:
                state.Genre = value;
                break;
            case MetadataField.Year:
                state.Year ??= VideoTags.ParseYear(value);
                break;
            case MetadataField.Studio:
                state.Studio = value;
                break;
            case MetadataField.Publisher:
                state.Publisher = value;
                break;
            case MetadataField.Director:
                state.Director = value;
                break;
            case MetadataField.Language:
                state.Language = VideoTags.NormalizeLanguage(value);
                break;
            case MetadataField.Software:
                state.Software = value;
                break;
            case MetadataField.Author:
                state.Author = value;
                break;
        }
    }

    private static bool TryMapMetadataKey(string key, out MetadataField field)
    {
        var normalized = key.StartsWith("com.apple.quicktime.", StringComparison.OrdinalIgnoreCase)
            ? key["com.apple.quicktime.".Length..].ToLowerInvariant()
            : key.ToLowerInvariant();

        field = normalized switch
        {
            "©nam" or "title" => MetadataField.Title,
            "©des" or "desc" or "description" => MetadataField.Description,
            "©cmt" or "comment" => MetadataField.Comment,
            "©gen" or "genre" => MetadataField.Genre,
            "©day" or "creationdate" or "date" => MetadataField.Year,
            "©st3" or "©std" or "studio" => MetadataField.Studio,
            "©pub" or "publisher" => MetadataField.Publisher,
            "©dir" or "director" => MetadataField.Director,
            "©lan" or "language" => MetadataField.Language,
            "©too" or "©swr" or "software" => MetadataField.Software,
            "©art" or "©aut" or "artist" or "author" => MetadataField.Author,
            _ => (MetadataField)(-1)
        };
        return (int)field >= 0;
    }

    private static string? DecodeLanguage(ushort packed)
    {
        var value = packed & 0x7FFF;
        if (value == 0)
        {
            return null;
        }

        var first = (char)(((value >> 10) & 0x1F) + 0x60);
        var second = (char)(((value >> 5) & 0x1F) + 0x60);
        var third = (char)((value & 0x1F) + 0x60);
        if (first is < 'a' or > 'z' || second is < 'a' or > 'z' || third is < 'a' or > 'z')
        {
            return null;
        }

        return new string([first, second, third]);
    }

    internal static string ResolveVideoCodec(string fourCc) => fourCc switch
    {
        "avc1" or "avc3" => "h264",
        "hvc1" or "hev1" => "hevc",
        "vp08" => "vp8",
        "vp09" => "vp9",
        "av01" => "av1",
        "mp4v" => "mpeg4",
        "mpg4" => "mpeg4",
        "s263" or "h263" => "h263",
        "jpeg" => "mjpeg",
        "png " => "png",
        _ => fourCc.Trim().ToLowerInvariant()
    };

    internal static string ResolveAudioCodec(string fourCc) => fourCc switch
    {
        "mp4a" => "aac",
        "alac" => "alac",
        "ac-3" => "ac3",
        "ec-3" => "eac3",
        "Opus" or "opus" => "opus",
        "dtsc" or "dtsh" or "dtsl" => "dts",
        "samr" => "amr-nb",
        "sawb" => "amr-wb",
        "sowt" or "twos" => "pcm",
        "lpcm" => "pcm",
        ".mp3" or "69 6D" => "mp3",
        _ => fourCc.Trim().ToLowerInvariant()
    };

    private sealed class WalkState
    {
        public WalkState(VideoPluginOptions options)
        {
            Options = options;
        }

        public VideoPluginOptions Options { get; }
        public int AtomsVisited { get; set; }
        public bool SawMovieHeader { get; set; }
        public bool IsQuickTime { get; set; }
        public bool IsVideoTrack { get; set; }
        public bool IsAudioTrack { get; set; }
        public string? Handler { get; set; }
        public List<string> TrakHandlers { get; } = [];
        public double? MovieDurationSeconds { get; set; }
        public double? TrackDurationSeconds { get; set; }
        public uint TrackTimescale { get; set; }
        public int? Width { get; set; }
        public int? Height { get; set; }
        public int? RotationDegrees { get; set; }
        public long? MoovStart { get; set; }
        public long? MoovEnd { get; set; }
        public int VideoStreamCount { get; set; }
        public int AudioStreamCount { get; set; }
        public string? Codec { get; set; }
        public string? AudioCodec { get; set; }
        public double? FrameRate { get; set; }
        public string? Title { get; set; }
        public string? Description { get; set; }
        public string? Comment { get; set; }
        public string? Genre { get; set; }
        public long? Year { get; set; }
        public string? Studio { get; set; }
        public string? Publisher { get; set; }
        public string? Director { get; set; }
        public string? Language { get; set; }
        public string? Software { get; set; }
        public string? Author { get; set; }
        public List<string> MetadataKeys { get; } = [];
        public List<(long? TrackId, string? Language)> SubtitleTracks { get; } = [];
        public List<long> ChapterTrackIds { get; } = [];
        public Dictionary<long, long> TrackSampleCounts { get; } = [];
        public long? CurrentTrackId { get; set; }
        public long? VideoTrackId { get; set; }
        public string? CurrentTrackLanguage { get; set; }

        public void BeginTrack()
        {
            IsVideoTrack = false;
            IsAudioTrack = false;
            Handler = null;
            TrackDurationSeconds = null;
            TrackTimescale = 0;
            CurrentTrackId = null;
            CurrentTrackLanguage = null;
        }
    }
}
