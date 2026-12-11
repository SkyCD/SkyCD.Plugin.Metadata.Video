namespace SkyCD.Plugin.Metadata.Video.Exceptions;

public sealed class VideoMissingMatroskaSegmentException()
    : VideoDecodeException("the Matroska file has no segment");
