namespace SkyCD.Plugin.Metadata.Video.Exceptions;

public sealed class VideoMissingMp4MovieException()
    : VideoDecodeException("the MP4 file has no movie header and no video sample entry");
