namespace SkyCD.Plugin.Metadata.Video.Exceptions;

public sealed class VideoInvalidEbmlHeaderException()
    : VideoDecodeException("the source does not start with an EBML header");
