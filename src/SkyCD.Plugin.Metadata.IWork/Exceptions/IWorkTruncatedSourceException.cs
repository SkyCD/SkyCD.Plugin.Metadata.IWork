using System;

namespace SkyCD.Plugin.Metadata.IWork.Exceptions;

public sealed class IWorkTruncatedSourceException(Exception innerException)
    : IWorkDecodeException("the source ended before its reported length", innerException);
