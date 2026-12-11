namespace SkyCD.Plugin.Metadata.Video.Exceptions;

public sealed class VideoUnsupportedEbmlTypeException()
    : VideoDecodeException("the EBML header does not declare a Matroska or WebM document type");
