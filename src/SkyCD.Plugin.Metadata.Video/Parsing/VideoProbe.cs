using System;
using System.Collections.Generic;

namespace SkyCD.Plugin.Metadata.Video.Parsing;

/// <summary>One stream inside the container, video or audio.</summary>
internal sealed record VideoStreamInfo(string Kind, string? Codec, double? FrameRate, int? Width, int? Height, int? Channels);

/// <summary>Everything the plugin learned about one source, in the terms the schema publishes.</summary>
internal sealed class VideoProbe
{
    /// <summary>Container detected from the bytes, not the file name.</summary>
    public required string Container { get; init; }

    public double? DurationSeconds { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public int? RotationDegrees { get; set; }
    public string? VideoCodec { get; set; }
    public string? AudioCodec { get; set; }
    public double? FrameRate { get; set; }
    public long? BitrateBps { get; set; }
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
    public int SubtitleStreamCount { get; private set; }
    public List<string> SubtitleLanguages { get; } = [];
    public int ChapterCount { get; set; }
    public List<VideoStreamInfo> Streams { get; } = [];

    public void AddSubtitleStream(string? language = null)
    {
        if (SubtitleStreamCount < VideoTags.MaxSubtitleStreams)
        {
            SubtitleStreamCount++;
        }

        VideoTags.AddLanguage(SubtitleLanguages, language);
    }

    public int VideoStreamCount
    {
        get
        {
            var count = 0;
            foreach (var stream in Streams)
            {
                if (stream.Kind == "video")
                {
                    count++;
                }
            }

            return count;
        }
    }

    public int AudioStreamCount
    {
        get
        {
            var count = 0;
            foreach (var stream in Streams)
            {
                if (stream.Kind == "audio")
                {
                    count++;
                }
            }

            return count;
        }
    }
}
