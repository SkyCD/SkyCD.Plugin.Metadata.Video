namespace SkyCD.Plugin.Metadata.Video.Exceptions;

public sealed class VideoInvalidAviHeaderException()
    : VideoDecodeException("the source is not a RIFF/AVI file");
