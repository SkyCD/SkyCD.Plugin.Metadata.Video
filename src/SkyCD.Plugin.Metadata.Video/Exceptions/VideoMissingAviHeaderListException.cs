namespace SkyCD.Plugin.Metadata.Video.Exceptions;

public sealed class VideoMissingAviHeaderListException()
    : VideoDecodeException("the AVI file has no header list");
