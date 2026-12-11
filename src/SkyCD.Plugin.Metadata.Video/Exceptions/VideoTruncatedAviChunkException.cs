namespace SkyCD.Plugin.Metadata.Video.Exceptions;

public sealed class VideoTruncatedAviChunkException()
    : VideoDecodeException("the AVI chunk is truncated");
