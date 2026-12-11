namespace SkyCD.Plugin.Metadata.IWork.Exceptions;

public sealed class IWorkEmptySourceException()
    : IWorkDecodeException("the source is empty");
