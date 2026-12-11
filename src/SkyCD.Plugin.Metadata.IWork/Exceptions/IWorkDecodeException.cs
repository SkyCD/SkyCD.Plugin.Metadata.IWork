using System;

namespace SkyCD.Plugin.Metadata.IWork.Exceptions;

/// <summary>
/// Exception thrown when a source claims to be an Apple iWork document but cannot be read.
/// </summary>
public abstract class IWorkDecodeException : Exception
{
    private const string PredefinedMessage = "The Apple iWork document could not be read.";

    protected IWorkDecodeException()
        : base(PredefinedMessage)
    {
    }

    protected IWorkDecodeException(string details)
        : base($"{PredefinedMessage} Details: {details}")
    {
    }

    protected IWorkDecodeException(string details, Exception innerException)
        : base($"{PredefinedMessage} Details: {details}", innerException)
    {
    }
}
