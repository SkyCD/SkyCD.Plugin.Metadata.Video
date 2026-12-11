namespace SkyCD.Plugin.Metadata.Video.Exceptions;

public sealed class VideoUnsupportedContainerReaderException(string container)
    : VideoDecodeException($"the container '{container}' has no reader");
