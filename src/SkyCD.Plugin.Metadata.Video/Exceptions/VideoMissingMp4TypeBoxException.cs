namespace SkyCD.Plugin.Metadata.Video.Exceptions;

public sealed class VideoMissingMp4TypeBoxException()
    : VideoDecodeException("the source does not start with an MP4 file type box");
