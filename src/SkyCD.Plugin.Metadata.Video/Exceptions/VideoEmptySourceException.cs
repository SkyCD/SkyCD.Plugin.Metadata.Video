namespace SkyCD.Plugin.Metadata.Video.Exceptions;

public sealed class VideoEmptySourceException()
    : VideoDecodeException("the source is empty");
