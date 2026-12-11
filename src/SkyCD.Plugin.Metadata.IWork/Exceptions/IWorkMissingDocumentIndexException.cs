namespace SkyCD.Plugin.Metadata.IWork.Exceptions;

public sealed class IWorkMissingDocumentIndexException(string indexName)
    : IWorkDecodeException($"the package does not contain {indexName}");
