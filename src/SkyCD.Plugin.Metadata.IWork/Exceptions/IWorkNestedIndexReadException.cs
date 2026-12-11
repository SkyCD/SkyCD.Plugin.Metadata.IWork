namespace SkyCD.Plugin.Metadata.IWork.Exceptions;

public sealed class IWorkNestedIndexReadException()
    : IWorkDecodeException("the nested index is larger than the configured bound or unreadable");
