using System;

namespace SkyCD.Plugin.Metadata.IWork.Exceptions;

public sealed class IWorkThumbnailReadException(Exception innerException)
    : IWorkDecodeException("the embedded thumbnail could not be read", innerException);
