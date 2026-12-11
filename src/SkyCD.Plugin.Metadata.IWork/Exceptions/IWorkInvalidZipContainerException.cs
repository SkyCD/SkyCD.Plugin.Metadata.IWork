using System;

namespace SkyCD.Plugin.Metadata.IWork.Exceptions;

public sealed class IWorkInvalidZipContainerException(string description, Exception innerException)
    : IWorkDecodeException($"the {description} is not a valid ZIP container", innerException);
