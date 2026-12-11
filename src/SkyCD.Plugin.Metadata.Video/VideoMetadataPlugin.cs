using SkyCD.SDK.Capabilities.Properties;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Video.Models;
using SkyCD.Plugin.Metadata.Video.Parsing;

namespace SkyCD.Plugin.Metadata.Video;

/// <summary>
/// Extracts container metadata from MP4, QuickTime, Matroska, WebM and AVI sources. No video frames are
/// decoded and the original is never modified.
/// </summary>
/// <remarks>
/// A field the container does not carry is omitted rather than published as zero, so an AVI file with no
/// rotation metadata simply has no <see cref="KnownPropertyKeys.RotationDegrees"/> field instead of claiming to be
/// upright.
/// </remarks>
public sealed class VideoMetadataPlugin : IMetadataGatherer
{
    public string SourceId => OutputSchemaId;
    public string DisplayName => "Video Metadata";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.File;
    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input,
        IDictionary<string, object> properties) => input.FileName is not null;

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    private readonly VideoPluginOptions options;

    public VideoMetadataPlugin()
        : this(VideoPluginOptions.Default)
    {
    }

    public VideoMetadataPlugin(VideoPluginOptions options)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public string OutputSchemaId => VideoSchema.MetadataSchemaId;
    public int OutputSchemaVersion => VideoSchema.MetadataSchemaVersion;
    public IReadOnlyList<string> OutputPropertyKeys => VideoSchema.MetadataPropertyKeys;
    public IReadOnlyDictionary<string, string>? OutputUnits => VideoSchema.MetadataUnits;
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
        if (!input.Stream.CanSeek)
            return MetadataGatheringResult.Skip(SourceId);

        var probe = await VideoProber.ProbeAsync(input, options, cancellationToken).ConfigureAwait(false);
        input.Progress?.Report(new MediaProgress(0.8));

        properties[KnownPropertyKeys.Container] = probe.Container;

        AddText(properties, KnownPropertyKeys.VideoCodec, probe.VideoCodec);
        AddText(properties, KnownPropertyKeys.AudioCodec, probe.AudioCodec);
        AddText(properties, KnownPropertyKeys.Title, probe.Title);
        AddInteger(properties, KnownPropertyKeys.Width, probe.Width);
        AddInteger(properties, KnownPropertyKeys.Height, probe.Height);
        AddInteger(properties, KnownPropertyKeys.Bitrate, probe.BitrateKbps);

        // Rotation is meaningful at zero — it means the container declared the video upright — so unlike the
        // other counts it is published whenever present. Containers with no rotation concept omit it.
        if (probe.RotationDegrees is { } rotation)
        {
            properties[KnownPropertyKeys.RotationDegrees] = rotation;
        }

        if (probe.DurationSeconds is > 0)
        {
            // Rounded to milliseconds: exact enough to display and sort, stable as a cached value.
            properties[KnownPropertyKeys.Duration] = Math.Round(probe.DurationSeconds.Value, 3);
        }

        if (probe.FrameRate is > 0)
        {
            properties[KnownPropertyKeys.FrameRate] = probe.FrameRate.Value;
        }

        if (probe.VideoStreamCount > 0)
        {
            properties[KnownPropertyKeys.VideoStreamCount] = probe.VideoStreamCount;
        }

        if (probe.AudioStreamCount > 0)
        {
            properties[KnownPropertyKeys.AudioStreamCount] = probe.AudioStreamCount;
        }

        input.Progress?.Report(new MediaProgress(1));
        return MetadataGatheringResult.Success(SourceId);
    }

    private static void AddText(IDictionary<string, object> properties, string key, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            properties[key] = text;
        }
    }

    private static void AddInteger(IDictionary<string, object> properties, string key, int? number)
    {
        if (number is > 0)
        {
            properties[key] = number.Value;
        }
    }
}
