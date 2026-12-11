using System;

namespace SkyCD.Plugin.Metadata.Video.Exceptions;

/// <summary>
/// Exception thrown when a source claims a video extension or MIME type but its container cannot be read.
/// </summary>
public abstract class VideoDecodeException : Exception
{
    private const string PredefinedMessage = "The video source could not be read.";

    protected VideoDecodeException()
        : base(PredefinedMessage)
    {
    }

    protected VideoDecodeException(string details)
        : base($"{PredefinedMessage} Details: {details}")
    {
    }

    protected VideoDecodeException(string details, Exception innerException)
        : base($"{PredefinedMessage} Details: {details}", innerException)
    {
    }
}
