using SkyCD.SDK.Services;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Properties;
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
    public string SourceId => VideoSchema.MetadataSchemaId;
    public string DisplayName => "Video Metadata";
    public bool IsSupported(MetadataGatheringInput input) =>
        input.MatchesFile(SupportedExtensions, SupportedContentTypes);

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    private readonly VideoPluginOptions options;

    public VideoMetadataPlugin(ITranslationService registry, VideoPluginOptions? options = null)
    {
        this.options = options ?? VideoPluginOptions.Default;
        ArgumentNullException.ThrowIfNull(registry);
        registry.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(VideoMetadataPlugin).Assembly,
            "SkyCD.Plugin.Metadata.Video.Translations."));
    }

    public IReadOnlyList<string> SupportedExtensions => VideoSchema.Extensions;
    public IReadOnlyList<string> SupportedContentTypes => VideoSchema.ContentTypes;
    public int GatheringPriority => 0;
    public bool IsOptIn => false;

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        if (input.FileName is null)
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
        AddText(properties, KnownPropertyKeys.Description, probe.Description);
        AddText(properties, KnownPropertyKeys.Comment, probe.Comment);
        AddText(properties, KnownPropertyKeys.Genre, probe.Genre);
        AddInteger(properties, KnownPropertyKeys.Year, probe.Year);
        AddText(properties, VideoSchema.Studio, probe.Studio);
        AddText(properties, VideoSchema.Publisher, probe.Publisher);
        AddText(properties, VideoSchema.Director, probe.Director);
        AddText(properties, VideoSchema.Language, probe.Language);
        AddText(properties, KnownPropertyKeys.Software, probe.Software);
        AddText(properties, KnownPropertyKeys.Author, probe.Author);
        AddInteger(properties, VideoSchema.SubtitleStreamCount, probe.SubtitleStreamCount > 0 ? probe.SubtitleStreamCount : null);
        if (probe.SubtitleLanguages.Count > 0)
        {
            properties[VideoSchema.SubtitleLanguages] = string.Join("; ", probe.SubtitleLanguages);
        }

        AddInteger(properties, VideoSchema.ChapterCount, probe.ChapterCount > 0 ? probe.ChapterCount : null);
        AddInteger(properties, KnownPropertyKeys.Width, probe.Width);
        AddInteger(properties, KnownPropertyKeys.Height, probe.Height);
        AddInteger(properties, KnownPropertyKeys.Bitrate, probe.BitrateBps);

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

    private static void AddInteger(IDictionary<string, object> properties, string key, long? number)
    {
        if (number is > 0)
        {
            properties[key] = number.Value;
        }
    }
}
