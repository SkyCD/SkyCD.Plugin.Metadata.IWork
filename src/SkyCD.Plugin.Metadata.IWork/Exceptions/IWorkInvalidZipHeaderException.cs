namespace SkyCD.Plugin.Metadata.IWork.Exceptions;

public sealed class IWorkInvalidZipHeaderException()
    : IWorkDecodeException("the source does not start with a ZIP container header");
