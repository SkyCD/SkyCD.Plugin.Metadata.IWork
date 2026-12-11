using System;

namespace SkyCD.Plugin.Metadata.IWork.Exceptions;

public sealed class IWorkPackageParseException(Exception innerException)
    : IWorkDecodeException("the package structure could not be parsed", innerException);
