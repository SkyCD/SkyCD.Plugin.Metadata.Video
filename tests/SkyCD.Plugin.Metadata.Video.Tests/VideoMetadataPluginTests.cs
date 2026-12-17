using SkyCD.SDK.Properties;
using System.Collections.Generic;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Video.Exceptions;
using Xunit;
using SkyCD.Plugin.Metadata.Video.Models;
using SkyCD.TestSupport;

namespace SkyCD.Plugin.Metadata.Video.Tests;

public class VideoMetadataPluginTests
{
    [Fact]
    public void Descriptor_ClaimsTheDocumentedVideoTypes()
    {
        var descriptor = new VideoMetadataPlugin(new RecordingTranslationService());

        Assert.Equal(VideoSchema.Extensions, descriptor.SupportedExtensions);
        Assert.Equal(VideoSchema.ContentTypes, descriptor.SupportedContentTypes);

        Assert.Contains(descriptor.SupportedExtensions, extension => extension == ".mp4");
        Assert.Contains(descriptor.SupportedExtensions, extension => extension == ".mkv");
        Assert.Contains(descriptor.SupportedExtensions, extension => extension == ".webm");
        Assert.Contains(descriptor.SupportedExtensions, extension => extension == ".avi");

        // .m4a belongs to the audio plugin, so it must not be claimed here.
        Assert.DoesNotContain(".m4a", descriptor.SupportedExtensions);
    }

    [Fact]
    public async Task Mp4_ReadsDurationSizeRotationCodecsAndFrameRate()
    {
        var result = await ExtractAsync(VideoFixtures.Mp4(), ".mp4", "video/mp4");

        Assert.Equal("mp4", Text(result, KnownPropertyKeys.Container));
        Assert.Equal(5.0, Number(result, KnownPropertyKeys.Duration));
        Assert.Equal(1920L, Integer(result, KnownPropertyKeys.Width));
        Assert.Equal(1080L, Integer(result, KnownPropertyKeys.Height));
        Assert.Equal(0L, Integer(result, KnownPropertyKeys.RotationDegrees));
        Assert.Equal("h264", Text(result, KnownPropertyKeys.VideoCodec));
        Assert.Equal("aac", Text(result, KnownPropertyKeys.AudioCodec));
        Assert.Equal(24.0, Number(result, KnownPropertyKeys.FrameRate));
        Assert.Equal(1L, Integer(result, KnownPropertyKeys.VideoStreamCount));
        Assert.Equal(1L, Integer(result, KnownPropertyKeys.AudioStreamCount));
        Assert.Equal("Test Video", Text(result, KnownPropertyKeys.Title));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public async Task Mp4_RotationIsReadFromTheTrackMatrix(int rotationDegrees)
    {
        var result = await ExtractAsync(VideoFixtures.Mp4(rotationDegrees: rotationDegrees), ".mp4", "video/mp4");

        Assert.Equal(rotationDegrees, Integer(result, KnownPropertyKeys.RotationDegrees));
    }

    [Fact]
    public async Task Mp4WithTrailingMovieBox_IsStillReadBySkippingTheMediaPayload()
    {
        var source = new ByteArrayMetadataStream(VideoFixtures.Mp4(videoFirst: false, mdatBytes: 2 * 1024 * 1024));
        var sourceLength = source.Length;

        var result = await GatherAsync(new VideoMetadataPlugin(new RecordingTranslationService()), ".mp4", "video/mp4", source, CancellationToken.None);

        Assert.Equal(5.0, Number(result, KnownPropertyKeys.Duration));
        Assert.Equal(1920L, Integer(result, KnownPropertyKeys.Width));

        // Walking the atom tree must not read the media payload it skips over.
        Assert.True(source.ChargedBytes < 64 * 1024,
            $"Reading metadata charged {source.ChargedBytes} bytes of a {sourceLength} byte file.");
    }

    [Fact]
    public async Task QuickTime_IsReportedAsItsOwnContainer()
    {
        var result = await ExtractAsync(VideoFixtures.QuickTime(), ".mov", "video/quicktime");

        Assert.Equal("mov", Text(result, KnownPropertyKeys.Container));
        Assert.Equal("hevc", Text(result, KnownPropertyKeys.VideoCodec));
        Assert.Null(Text(result, KnownPropertyKeys.Title));
    }

    [Fact]
    public async Task Mp4_PublishesDescriptiveTagsSubtitleTracksAndChapters()
    {
        var result = await ExtractAsync(VideoFixtures.Mp4(
            description: "A description",
            comment: "A comment",
            genre: "Documentary",
            date: "2024-05-01",
            studio: "Studio One",
            publisher: "Publisher One",
            director: "Director One",
            language: "eng",
            software: "Encoder One",
            author: "Author One",
            subtitleLanguages: ["eng", "fra"],
            chapterCount: 3), ".mp4", "video/mp4");

        Assert.Equal("Test Video", Text(result, KnownPropertyKeys.Title));
        Assert.Equal("A description", Text(result, KnownPropertyKeys.Description));
        Assert.Equal("A comment", Text(result, KnownPropertyKeys.Comment));
        Assert.Equal("Documentary", Text(result, KnownPropertyKeys.Genre));
        Assert.Equal(2024L, Integer(result, KnownPropertyKeys.Year));
        Assert.Equal("Studio One", Text(result, VideoSchema.Studio));
        Assert.Equal("Publisher One", Text(result, VideoSchema.Publisher));
        Assert.Equal("Director One", Text(result, VideoSchema.Director));
        Assert.Equal("eng", Text(result, VideoSchema.Language));
        Assert.Equal("Encoder One", Text(result, KnownPropertyKeys.Software));
        Assert.Equal("Author One", Text(result, KnownPropertyKeys.Author));
        Assert.Equal(1L, Integer(result, KnownPropertyKeys.VideoStreamCount));
        Assert.Equal(1L, Integer(result, KnownPropertyKeys.AudioStreamCount));
        Assert.Equal(2L, Integer(result, VideoSchema.SubtitleStreamCount));
        Assert.Equal("eng; fra", Text(result, VideoSchema.SubtitleLanguages));
        Assert.Equal(3L, Integer(result, VideoSchema.ChapterCount));
    }

    [Fact]
    public async Task QuickTime_PublishesMetadataKeysTagsAndSubtitleLanguages()
    {
        var result = await ExtractAsync(VideoFixtures.Mp4(
            videoCodec: "hvc1",
            title: null,
            brand: "qt  ",
            useMetadataKeys: true,
            description: "Key description",
            comment: "Key comment",
            genre: "Short",
            date: "2023-12-31",
            studio: "Key Studio",
            publisher: "Key Publisher",
            director: "Key Director",
            language: "spa",
            software: "Key Encoder",
            author: "Key Author",
            subtitleLanguages: ["spa"],
            chapterCount: 1), ".mov", "video/quicktime");

        Assert.Equal("mov", Text(result, KnownPropertyKeys.Container));
        Assert.Equal("Key description", Text(result, KnownPropertyKeys.Description));
        Assert.Equal("Key comment", Text(result, KnownPropertyKeys.Comment));
        Assert.Equal("Short", Text(result, KnownPropertyKeys.Genre));
        Assert.Equal(2023L, Integer(result, KnownPropertyKeys.Year));
        Assert.Equal("Key Studio", Text(result, VideoSchema.Studio));
        Assert.Equal("Key Publisher", Text(result, VideoSchema.Publisher));
        Assert.Equal("Key Director", Text(result, VideoSchema.Director));
        Assert.Equal("spa", Text(result, VideoSchema.Language));
        Assert.Equal("Key Encoder", Text(result, KnownPropertyKeys.Software));
        Assert.Equal("Key Author", Text(result, KnownPropertyKeys.Author));
        Assert.Equal(1L, Integer(result, VideoSchema.SubtitleStreamCount));
        Assert.Equal("spa", Text(result, VideoSchema.SubtitleLanguages));
        Assert.Equal(1L, Integer(result, VideoSchema.ChapterCount));
    }

    [Fact]
    public async Task Matroska_PublishesTagsSubtitleLanguagesAndChapters()
    {
        var result = await ExtractAsync(VideoFixtures.Matroska(
            description: "MKV description",
            comment: "MKV comment",
            genre: "Sci-Fi",
            date: "2021-08-09",
            studio: "MKV Studio",
            publisher: "MKV Publisher",
            director: "MKV Director",
            language: "jpn",
            software: "MKVToolNix",
            author: "MKV Author",
            subtitleLanguages: ["eng", "deu"],
            chapters: 2), ".mkv", "video/x-matroska");

        Assert.Equal("Test Matroska", Text(result, KnownPropertyKeys.Title));
        Assert.Equal("MKV description", Text(result, KnownPropertyKeys.Description));
        Assert.Equal("MKV comment", Text(result, KnownPropertyKeys.Comment));
        Assert.Equal("Sci-Fi", Text(result, KnownPropertyKeys.Genre));
        Assert.Equal(2021L, Integer(result, KnownPropertyKeys.Year));
        Assert.Equal("MKV Studio", Text(result, VideoSchema.Studio));
        Assert.Equal("MKV Publisher", Text(result, VideoSchema.Publisher));
        Assert.Equal("MKV Director", Text(result, VideoSchema.Director));
        Assert.Equal("jpn", Text(result, VideoSchema.Language));
        Assert.Equal("MKVToolNix", Text(result, KnownPropertyKeys.Software));
        Assert.Equal("MKV Author", Text(result, KnownPropertyKeys.Author));
        Assert.Equal(2L, Integer(result, VideoSchema.SubtitleStreamCount));
        Assert.Equal("eng; deu", Text(result, VideoSchema.SubtitleLanguages));
        Assert.Equal(2L, Integer(result, VideoSchema.ChapterCount));
    }

    [Fact]
    public async Task Matroska_UsesWritingAppAsSoftwareFallback()
    {
        var result = await ExtractAsync(VideoFixtures.Matroska(writingApp: "Writer 2.0"),
            ".mkv", "video/x-matroska");

        Assert.Equal("Writer 2.0", Text(result, KnownPropertyKeys.Software));
    }

    [Fact]
    public async Task Webm_PublishesTagsSubtitleCountAndChapters()
    {
        var result = await ExtractAsync(VideoFixtures.Matroska(
            docType: "webm",
            title: "Test WebM",
            description: "WebM description",
            genre: "News",
            subtitleLanguages: ["eng"],
            chapters: 1), ".webm", "video/webm");

        Assert.Equal("webm", Text(result, KnownPropertyKeys.Container));
        Assert.Equal("WebM description", Text(result, KnownPropertyKeys.Description));
        Assert.Equal("News", Text(result, KnownPropertyKeys.Genre));
        Assert.Equal(1L, Integer(result, VideoSchema.SubtitleStreamCount));
        Assert.Equal("eng", Text(result, VideoSchema.SubtitleLanguages));
        Assert.Equal(1L, Integer(result, VideoSchema.ChapterCount));
    }

    [Fact]
    public async Task Avi_PublishesInfoTagsAndSubtitleStreamCount()
    {
        var result = await ExtractAsync(VideoFixtures.Avi(
            title: "AVI Title",
            description: "AVI description",
            comment: "AVI comment",
            genre: "Drama",
            date: "1999-01-02",
            studio: "AVI Studio",
            publisher: "AVI Publisher",
            director: "AVI Director",
            language: "fra",
            software: "AVI Encoder",
            author: "AVI Author",
            withSubtitleStream: true), ".avi", "video/x-msvideo");

        Assert.Equal("AVI Title", Text(result, KnownPropertyKeys.Title));
        Assert.Equal("AVI description", Text(result, KnownPropertyKeys.Description));
        Assert.Equal("AVI comment", Text(result, KnownPropertyKeys.Comment));
        Assert.Equal("Drama", Text(result, KnownPropertyKeys.Genre));
        Assert.Equal(1999L, Integer(result, KnownPropertyKeys.Year));
        Assert.Equal("AVI Studio", Text(result, VideoSchema.Studio));
        Assert.Equal("AVI Publisher", Text(result, VideoSchema.Publisher));
        Assert.Equal("AVI Director", Text(result, VideoSchema.Director));
        Assert.Equal("fra", Text(result, VideoSchema.Language));
        Assert.Equal("AVI Encoder", Text(result, KnownPropertyKeys.Software));
        Assert.Equal("AVI Author", Text(result, KnownPropertyKeys.Author));
        Assert.Equal(1L, Integer(result, VideoSchema.SubtitleStreamCount));
        Assert.Null(Text(result, VideoSchema.SubtitleLanguages));
        Assert.Null(Integer(result, VideoSchema.ChapterCount));
    }

    [Fact]
    public async Task VideosWithoutDescriptiveTags_OmitTheOptionalFields()
    {
        var result = await ExtractAsync(VideoFixtures.Mp4(title: null), ".mp4", "video/mp4");

        Assert.Null(Text(result, KnownPropertyKeys.Description));
        Assert.Null(Text(result, KnownPropertyKeys.Comment));
        Assert.Null(Text(result, KnownPropertyKeys.Genre));
        Assert.Null(Integer(result, KnownPropertyKeys.Year));
        Assert.Null(Text(result, VideoSchema.Studio));
        Assert.Null(Text(result, VideoSchema.Publisher));
        Assert.Null(Text(result, VideoSchema.Director));
        Assert.Null(Text(result, VideoSchema.Language));
        Assert.Null(Text(result, KnownPropertyKeys.Software));
        Assert.Null(Text(result, KnownPropertyKeys.Author));
        Assert.Null(Integer(result, VideoSchema.SubtitleStreamCount));
        Assert.Null(Text(result, VideoSchema.SubtitleLanguages));
        Assert.Null(Integer(result, VideoSchema.ChapterCount));
    }

    [Fact]
    public async Task VideoTagsAndCounts_AreBounded()
    {
        var longDescription = new string('x', 600);
        var result = await ExtractAsync(VideoFixtures.Mp4(
            description: longDescription,
            subtitleLanguages: Enumerable.Repeat("eng", 70).ToArray(),
            chapterCount: 513), ".mp4", "video/mp4");

        Assert.Equal(512, Text(result, KnownPropertyKeys.Description)?.Length);
        Assert.Equal(64L, Integer(result, VideoSchema.SubtitleStreamCount));
        Assert.Equal("eng", Text(result, VideoSchema.SubtitleLanguages));
        Assert.Equal(512L, Integer(result, VideoSchema.ChapterCount));
    }

    [Fact]
    public async Task VideoWithoutAnAudioTrack_OmitsAudioFieldsRatherThanZeroingThem()
    {
        var result = await ExtractAsync(VideoFixtures.Mp4(withAudioTrack: false), ".mp4", "video/mp4");

        Assert.Equal(1L, Integer(result, KnownPropertyKeys.VideoStreamCount));
        Assert.Null(Integer(result, KnownPropertyKeys.AudioStreamCount));
        Assert.Null(Text(result, KnownPropertyKeys.AudioCodec));
    }

    [Fact]
    public async Task UnknownCodec_IsPublishedAsItsRawIdentifierInsteadOfFailing()
    {
        // Container recognition is separate from codec availability: the tree is read whatever the codec is.
        var result = await ExtractAsync(VideoFixtures.Mp4(videoCodec: "zzzz"), ".mp4", "video/mp4");

        Assert.Equal("zzzz", Text(result, KnownPropertyKeys.VideoCodec));
        Assert.Equal(5.0, Number(result, KnownPropertyKeys.Duration));
        Assert.Equal(1920L, Integer(result, KnownPropertyKeys.Width));
    }

    [Fact]
    public async Task Matroska_ReadsInfoTracksAndStreamFacts()
    {
        var result = await ExtractAsync(VideoFixtures.Matroska(), ".mkv", "video/x-matroska");

        Assert.Equal("mkv", Text(result, KnownPropertyKeys.Container));
        Assert.Equal(5.0, Number(result, KnownPropertyKeys.Duration));
        Assert.Equal(1280L, Integer(result, KnownPropertyKeys.Width));
        Assert.Equal(720L, Integer(result, KnownPropertyKeys.Height));
        Assert.Equal("vp9", Text(result, KnownPropertyKeys.VideoCodec));
        Assert.Equal("opus", Text(result, KnownPropertyKeys.AudioCodec));
        Assert.Equal(30.0, Number(result, KnownPropertyKeys.FrameRate));
        Assert.Equal("Test Matroska", Text(result, KnownPropertyKeys.Title));

        // Without a projection element there is no declared rotation, so the field is absent, not zero.
        Assert.Null(Integer(result, KnownPropertyKeys.RotationDegrees));
    }

    [Fact]
    public async Task Matroska_ReadsRotationFromTheProjectionElement()
    {
        var result = await ExtractAsync(
            VideoFixtures.Matroska(projectionRoll: 270.0), ".mkv", "video/x-matroska");

        Assert.Equal(270L, Integer(result, KnownPropertyKeys.RotationDegrees));
    }

    [Fact]
    public async Task Matroska_PrefersDisplayDimensionsOverPixelDimensions()
    {
        var result = await ExtractAsync(
            VideoFixtures.Matroska(pixelWidth: 1920, pixelHeight: 1080, displayWidth: 1440, displayHeight: 1080),
            ".mkv", "video/x-matroska");

        Assert.Equal(1440L, Integer(result, KnownPropertyKeys.Width));
        Assert.Equal(1080L, Integer(result, KnownPropertyKeys.Height));
    }

    [Fact]
    public async Task MatroskaWithUnknownSegmentSize_IsStillRead()
    {
        var result = await ExtractAsync(
            VideoFixtures.Matroska(unknownSegmentSize: true), ".mkv", "video/x-matroska");

        Assert.Equal(5.0, Number(result, KnownPropertyKeys.Duration));
        Assert.Equal("vp9", Text(result, KnownPropertyKeys.VideoCodec));
    }

    [Fact]
    public async Task Webm_IsReportedAsItsOwnContainer()
    {
        var result = await ExtractAsync(VideoFixtures.Webm(), ".webm", "video/webm");

        Assert.Equal("webm", Text(result, KnownPropertyKeys.Container));
        Assert.Equal("Test WebM", Text(result, KnownPropertyKeys.Title));
    }

    [Fact]
    public async Task Avi_ReadsMainHeaderStreamHeaderAndFormats()
    {
        var result = await ExtractAsync(VideoFixtures.Avi(), ".avi", "video/x-msvideo");

        Assert.Equal("avi", Text(result, KnownPropertyKeys.Container));
        Assert.Equal(10.0, Number(result, KnownPropertyKeys.Duration));
        Assert.Equal(640L, Integer(result, KnownPropertyKeys.Width));
        Assert.Equal(480L, Integer(result, KnownPropertyKeys.Height));
        Assert.Equal("h264", Text(result, KnownPropertyKeys.VideoCodec));
        Assert.Equal("mp3", Text(result, KnownPropertyKeys.AudioCodec));
        Assert.Equal(25.0, Number(result, KnownPropertyKeys.FrameRate));
        Assert.Equal(1L, Integer(result, KnownPropertyKeys.VideoStreamCount));
        Assert.Equal(1L, Integer(result, KnownPropertyKeys.AudioStreamCount));

        // AVI has no standard rotation field, so nothing is claimed rather than a default of zero.
        Assert.Null(Integer(result, KnownPropertyKeys.RotationDegrees));
    }

    [Fact]
    public async Task AviWithoutAnAudioStream_OmitsAudioFields()
    {
        var result = await ExtractAsync(VideoFixtures.Avi(withAudioStream: false), ".avi", "video/x-msvideo");

        Assert.Null(Text(result, KnownPropertyKeys.AudioCodec));
        Assert.Null(Integer(result, KnownPropertyKeys.AudioStreamCount));
    }

    [Theory]
    [InlineData("video/mp4", "mp4")]
    [InlineData("video/x-matroska", "mkv")]
    [InlineData("video/webm", "webm")]
    [InlineData("video/x-msvideo", "avi")]
    public async Task ContainerIsDetectedFromBytes_EvenWithAWrongExtension(
        string contentType, string expectedContainer)
    {
        var video = expectedContainer switch
        {
            "mp4" => VideoFixtures.Mp4(),
            "mkv" => VideoFixtures.Matroska(),
            "webm" => VideoFixtures.Webm(),
            _ => VideoFixtures.Avi()
        };

        var result = await ExtractAsync(video, ".unknown", contentType);

        Assert.Equal(expectedContainer, Text(result, KnownPropertyKeys.Container));
    }

    [Theory]
    [InlineData(".mp4", "video/mp4")]
    [InlineData(".mkv", "video/x-matroska")]
    [InlineData(".webm", "video/webm")]
    [InlineData(".avi", "video/x-msvideo")]
    public async Task NonVideoBytes_FailWithADecodeErrorForEachClaimedExtension(string extension, string contentType)
    {
        await Assert.ThrowsAnyAsync<VideoDecodeException>(
            () => ExtractAsync(VideoFixtures.NotVideo(), extension, contentType));
    }

    [Theory]
    [InlineData(".mp4", "video/mp4")]
    [InlineData(".mkv", "video/x-matroska")]
    [InlineData(".avi", "video/x-msvideo")]
    public async Task TruncatedContainers_FailWithADecodeError(string extension, string contentType)
    {
        var video = extension switch
        {
            ".mp4" => VideoFixtures.Mp4(),
            ".mkv" => VideoFixtures.Matroska(),
            _ => VideoFixtures.Avi()
        };

        await Assert.ThrowsAnyAsync<VideoDecodeException>(
            () => ExtractAsync(VideoFixtures.HeaderOnly(video, 24), extension, contentType));
    }

    [Fact]
    public async Task EmptySource_FailsWithADecodeError()
    {
        await Assert.ThrowsAnyAsync<VideoDecodeException>(() => ExtractAsync([], ".mp4", "video/mp4"));
    }

    [Fact]
    public async Task CancelledToken_StopsBeforeReadingTheSource()
    {
        var video = VideoFixtures.Mp4();
        var source = new ByteArrayMetadataStream(video);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GatherAsync(new VideoMetadataPlugin(new RecordingTranslationService()), ".mp4", "video/mp4", source, cancelled.Token));

        Assert.Equal(0, source.ChargedBytes);
    }

    [Fact]
    public async Task MetadataReading_ChargesOnlyForTheHeadersItWalks()
    {
        var video = VideoFixtures.Mp4(mdatBytes: 4 * 1024 * 1024);
        var source = new ByteArrayMetadataStream(video);

        var result = await GatherAsync(new VideoMetadataPlugin(new RecordingTranslationService()), ".mp4", "video/mp4", source, CancellationToken.None);

        Assert.Equal(5.0, Number(result, KnownPropertyKeys.Duration));
        Assert.True(source.ChargedBytes < 64 * 1024,
            $"Metadata charged {source.ChargedBytes} of {video.Length} bytes; payloads must be skipped, not read.");
    }

    [Fact]
    public async Task ExhaustedHostBudget_SurfacesAsAProviderFailure()
    {
        var video = VideoFixtures.Mp4();
        var source = new ByteArrayMetadataStream(video, budget: 8);

        await Assert.ThrowsAsync<InvalidOperationException>(() => GatherAsync(new VideoMetadataPlugin(new RecordingTranslationService()), ".mp4", "video/mp4", source, CancellationToken.None));
    }

    [Fact]
    public async Task Extraction_LeavesTheSourceBytesUnchanged()
    {
        var video = VideoFixtures.Mp4();
        var before = (byte[])video.Clone();

        await ExtractAsync(video, ".mp4", "video/mp4");

        Assert.Equal(before, video);
    }

    internal static Task<Dictionary<string, object>> ExtractAsync(byte[] video, string extension, string? contentType) =>
        GatherAsync(new VideoMetadataPlugin(new RecordingTranslationService()), extension, contentType, new ByteArrayMetadataStream(video), CancellationToken.None);

    internal static async Task<byte[]?> GetPosterAsync(VideoPosterPlugin plugin, string extension,
        string? contentType, ByteArrayMetadataStream source, CancellationToken token)
    {
        var properties = await GatherAsync(plugin, extension, contentType, source, token);
        return properties.GetValueOrDefault(KnownPropertyKeys.Thumbnail) as byte[];
    }

    private static async Task<Dictionary<string, object>> GatherAsync(IMetadataGatherer gatherer, string extension,
        string? contentType, ByteArrayMetadataStream source, CancellationToken token)
    {
        using (source)
        using (var input = new MetadataGatheringInput("fixture" + extension, source))
        {
            var properties = new Dictionary<string, object>();
            if (contentType is not null) properties[KnownPropertyKeys.MimeType] = contentType;
            await gatherer.GatherAsync(MetadataTarget.FilePath("fixture" + extension), properties, input, token);
            properties.Remove(KnownPropertyKeys.MimeType);
            return properties;
        }
    }

    internal static string? Text(Dictionary<string, object> properties, string key) =>
        properties.GetValueOrDefault(key) as string;

    internal static long? Integer(Dictionary<string, object> properties, string key) =>
        properties.TryGetValue(key, out var value) ? Convert.ToInt64(value) : null;

    internal static double? Number(Dictionary<string, object> properties, string key) =>
        properties.GetValueOrDefault(key) as double?;
}
