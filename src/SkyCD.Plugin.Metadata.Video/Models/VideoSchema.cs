using SkyCD.SDK.Capabilities.Properties;
using System.Collections.Generic;
using SkyCD.SDK.Capabilities.Media;

namespace SkyCD.Plugin.Metadata.Video.Models;

/// <summary>
/// Stable schema identities, field keys and source types published by the video plugin. Field keys and units
/// are part of the cached-data contract: changing the meaning or unit of a field requires a new schema
/// version, because the host keys stored results by schema id and version.
/// </summary>
public static class VideoSchema
{
    public const string MetadataSchemaId = "skycd.video.metadata";
    public const int MetadataSchemaVersion = 2;

    public const string PreviewSchemaId = "skycd.video.preview";
    public const int PreviewSchemaVersion = 2;

    /// <summary>
    /// Extensions the plugin claims. <c>.m4a</c> is absent because that is the audio plugin's M4A entry
    /// point; <c>.mp4</c> and <c>.m4v</c> are video containers and belong here.
    /// </summary>
    public static readonly IReadOnlyList<string> Extensions =
        [".mp4", ".m4v", ".mov", ".mkv", ".webm", ".avi"];

    public static readonly IReadOnlyList<string> ContentTypes =
        ["video/mp4", "video/quicktime", "video/x-matroska", "video/webm", "video/x-msvideo", "video/avi"];

    public static MediaMetadataSchema Metadata { get; } = new(MetadataSchemaId, MetadataSchemaVersion,
    [
        new MediaMetadataField(KnownPropertyKeys.Container),
        new MediaMetadataField(KnownPropertyKeys.Duration, "s"),
        new MediaMetadataField(KnownPropertyKeys.Width, "px"),
        new MediaMetadataField(KnownPropertyKeys.Height, "px"),
        new MediaMetadataField(KnownPropertyKeys.RotationDegrees, "deg"),
        new MediaMetadataField(KnownPropertyKeys.VideoCodec),
        new MediaMetadataField(KnownPropertyKeys.AudioCodec),
        new MediaMetadataField(KnownPropertyKeys.FrameRate, "fps"),
        new MediaMetadataField(KnownPropertyKeys.Bitrate, "kbps"),
        new MediaMetadataField(KnownPropertyKeys.VideoStreamCount),
        new MediaMetadataField(KnownPropertyKeys.AudioStreamCount),
        new MediaMetadataField(KnownPropertyKeys.Title)
    ]);

    /// <summary>Preview results carry the poster frame itself rather than values, so the schema is identity only.</summary>
    public static MediaMetadataSchema Preview { get; } = new(PreviewSchemaId, PreviewSchemaVersion, [new MediaMetadataField(KnownPropertyKeys.Thumbnail)]);
}
