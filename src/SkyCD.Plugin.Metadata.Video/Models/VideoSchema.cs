using System;
using SkyCD.SDK.Properties;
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

    /// <summary>Version 2 adds descriptive tags, subtitle streams and chapter counts.</summary>
    public const int SchemaVersion = 2;

    public const string PreviewSchemaId = "skycd.video.preview";

    public const string Studio = "Studio";
    public const string Publisher = "Publisher";
    public const string Director = "Director";
    public const string Language = "Language";
    public const string SubtitleStreamCount = "SubtitleStreamCount";
    public const string SubtitleLanguages = "SubtitleLanguages";
    public const string ChapterCount = "ChapterCount";

    /// <summary>
    /// Extensions the plugin claims. <c>.m4a</c> is absent because that is the audio plugin's M4A entry
    /// point; <c>.mp4</c> and <c>.m4v</c> are video containers and belong here.
    /// </summary>
    public static readonly IReadOnlyList<string> Extensions =
        [".mp4", ".m4v", ".mov", ".mkv", ".webm", ".avi"];

    public static readonly IReadOnlyList<string> ContentTypes =
        ["video/mp4", "video/quicktime", "video/x-matroska", "video/webm", "video/x-msvideo", "video/avi"];

    /// <summary>Preview results carry the poster frame itself rather than values, so the schema is identity only.</summary>
}
