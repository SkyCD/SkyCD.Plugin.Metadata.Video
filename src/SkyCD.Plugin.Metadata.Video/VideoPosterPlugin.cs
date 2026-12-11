using SkyCD.SDK.Capabilities.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Video.Models;
using SkyCD.Plugin.Metadata.Video.Parsing;

namespace SkyCD.Plugin.Metadata.Video;

/// <summary>
/// Produces one bounded poster frame per video, when a decoder is available.
/// </summary>
/// <remarks>
/// Frames are decoded in-process by the OpenCV videoio backend that ships with the plugin, so a fresh install
/// stores a poster without any external tool. An operator-supplied FFmpeg binary remains a fallback for
/// codecs OpenCV's bundled backend cannot decode and for platforms without the Windows native runtime; when
/// neither can produce a frame, and when the source is larger than what may be read, the capability returns
/// no artifact: the metadata result stands on its own and the browser shows the honest "no preview stored"
/// state. Nothing is ever downloaded.
/// </remarks>
public sealed class VideoPosterPlugin : IMetadataGatherer
{
    public string SourceId => OutputSchemaId;
    public string DisplayName => "Video Poster";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.File;
    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input,
        IDictionary<string, object> properties) => input.FileName is not null;

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    private const int PipeChunkBytes = 256 * 1024;

    private readonly VideoPluginOptions options;
    private readonly IVideoFrameExtractor extractor;

    public VideoPosterPlugin()
        : this(VideoPluginOptions.Default)
    {
    }

    public VideoPosterPlugin(VideoPluginOptions options)
        : this(options, new CompositeVideoFrameExtractor(options))
    {
    }

    /// <summary>Hosts and tests may supply their own extractor; discovery then never runs.</summary>
    public VideoPosterPlugin(VideoPluginOptions options, IVideoFrameExtractor extractor)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
        this.extractor = extractor ?? throw new ArgumentNullException(nameof(extractor));
    }

    public string OutputSchemaId => VideoSchema.PreviewSchemaId;
    public int OutputSchemaVersion => VideoSchema.PreviewSchemaVersion;
    public IReadOnlyList<string> OutputPropertyKeys => VideoSchema.PreviewPropertyKeys;
    public IReadOnlyDictionary<string, string>? OutputUnits => null;
    public IReadOnlyList<string> SupportedExtensions => VideoSchema.Extensions;
    public IReadOnlyList<string> SupportedContentTypes => VideoSchema.ContentTypes;
    public int GatheringPriority => 0;
    public bool IsOptIn => false;

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        if (!IsSupported(target, input, properties))
            return MetadataGatheringResult.Skip(SourceId);

        cancellationToken.ThrowIfCancellationRequested();

        if (!extractor.IsAvailable)
        {
            return MetadataGatheringResult.Skip(SourceId);
        }

        var source = input.Stream;
        var length = source.CanSeek ? source.Length : 0;
        if (length <= 0 || length > options.MaxPosterSourceBytes)
        {
            // Too large to hand to a decoder within the host budget; metadata-only is the documented outcome.
            input.Progress?.Report(new MediaProgress(1));
            return MetadataGatheringResult.Skip(SourceId);
        }

        // Probe first so a source that is not a readable video container never reaches the decoder.
        _ = await VideoProber.ProbeAsync(input, options, cancellationToken).ConfigureAwait(false);
        input.Progress?.Report(new MediaProgress(0.3));

        var frame = await extractor.ExtractJpegAsync(
            (stream, token) => PipeSourceAsync(input, stream, length, token),
            options.PosterTimestampSeconds,
            options.MaxPosterDimension,
            cancellationToken).ConfigureAwait(false);

        input.Progress?.Report(new MediaProgress(1));

        if (frame is null || frame.Length == 0)
        {
            return MetadataGatheringResult.Skip(SourceId);
        }

        properties[KnownPropertyKeys.Thumbnail] = new MediaPreviewArtifact("image/jpeg", frame);
        return MetadataGatheringResult.Success(SourceId);
    }

    private static async Task PipeSourceAsync(MetadataGatheringInput input, Stream target, long length,
        CancellationToken cancellationToken)
    {
        using var range = input.OpenFileStream(0, length);
        await range.CopyToAsync(target, PipeChunkBytes, cancellationToken).ConfigureAwait(false);
        await target.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
