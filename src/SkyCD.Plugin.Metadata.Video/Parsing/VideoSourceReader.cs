using System;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Video.Exceptions;

namespace SkyCD.Plugin.Metadata.Video.Parsing;

/// <summary>
/// Bounded random-access reader over the host's <see cref="MetadataGatheringInput"/>.
/// </summary>
/// <remarks>
/// Video containers are gigabytes while their metadata is kilobytes, so readers walk atom and element trees
/// by reading small headers and skipping payload by offset rather than streaming. The host charges only the
/// bytes actually read, which is what makes a trailing MP4 <c>moov</c> box or a Matroska seek head affordable.
/// A read that exhausts the host's budget surfaces the host's own exception on this plugin's stack, where it
/// becomes an ordinary provider failure.
/// </remarks>
internal sealed class VideoSourceReader
{
    private readonly MetadataGatheringInput input;

    public VideoSourceReader(MetadataGatheringInput input)
    {
        this.input = input ?? throw new ArgumentNullException(nameof(input));
        Length = input.Stream.Length;
        if (Length <= 0)
        {
            throw new VideoDecodeException("the source is empty");
        }
    }

    public long Length { get; }

    /// <summary>Reads up to <paramref name="count"/> bytes, returning fewer only at the end of the source.</summary>
    public async Task<ReadOnlyMemory<byte>> ReadAsync(long offset, int count, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (offset < 0 || offset >= Length || count <= 0)
        {
            return ReadOnlyMemory<byte>.Empty;
        }

        var clamped = (int)Math.Min(count, Length - offset);
        using var range = input.OpenFileStream(offset, clamped);
        var buffer = new byte[clamped];
        var read = await range.ReadAtLeastAsync(buffer, clamped, false, cancellationToken)
            .ConfigureAwait(false);
        return buffer.AsMemory(0, read);
    }

    public async Task<byte[]> ReadBytesAsync(long offset, int count, CancellationToken cancellationToken)
    {
        var memory = await ReadAsync(offset, count, cancellationToken).ConfigureAwait(false);
        return memory.ToArray();
    }

    /// <summary>Reads the final <paramref name="count"/> bytes, where a trailing MP4 <c>moov</c> often lives.</summary>
    public Task<byte[]> ReadTailAsync(int count, CancellationToken cancellationToken)
    {
        var size = (int)Math.Min(count, Length);
        return ReadBytesAsync(Length - size, size, cancellationToken);
    }
}
