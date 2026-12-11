using SkyCD.SDK.Capabilities.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OfficeIMO.IWork;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.IWork.Exceptions;
using SkyCD.Plugin.Metadata.IWork.Models;
using SkyCD.Plugin.Metadata.IWork.Parsing;

namespace SkyCD.Plugin.Metadata.IWork;

/// <summary>
/// Publishes the raster thumbnail an Apple iWork document carries for browsing and Quick Look.
/// </summary>
/// <remarks>
/// The thumbnail is already stored inside the package, so the capability copies those bytes instead of
/// rendering anything. A protected package encrypts its members and a package may carry no raster preview at
/// all; both cases return an empty artifact list, which the host records as an explicit "no preview".
/// </remarks>
public sealed class IWorkPreviewPlugin : IMetadataGatherer
{
    public string SourceId => OutputSchemaId;
    public string DisplayName => "iWork Preview";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.File;
    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input,
        IDictionary<string, object> properties) => input.FileName is not null;

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    private readonly IWorkPluginOptions options;

    public IWorkPreviewPlugin()
        : this(IWorkPluginOptions.Default)
    {
    }

    public IWorkPreviewPlugin(IWorkPluginOptions options)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public string OutputSchemaId => IWorkSchema.PreviewSchemaId;
    public int OutputSchemaVersion => IWorkSchema.PreviewSchemaVersion;
    public IReadOnlyList<string> OutputPropertyKeys => IWorkSchema.PreviewPropertyKeys;
    public IReadOnlyDictionary<string, string>? OutputUnits => null;
    public IReadOnlyList<string> SupportedExtensions => IWorkSchema.Extensions;
    public IReadOnlyList<string> SupportedContentTypes => IWorkSchema.ContentTypes;
    public int GatheringPriority => 0;
    public bool IsOptIn => false;

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        if (!IsSupported(target, input, properties))
            return MetadataGatheringResult.Skip(SourceId);

        var data = await IWorkSourceReader
            .ReadAllAsync(input, properties, options.MaxSourceBytes, cancellationToken)
            .ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();
        input.Progress?.Report(new MediaProgress(0.3));

        using var package = IWorkPackage.Open(data, options);
        using var document = IWorkDocumentLoader.TryOpen(package, data, options, cancellationToken);

        var preview = document?.PreferredRasterPreview;
        if (preview?.MediaType is not { } mediaType)
        {
            input.Progress?.Report(new MediaProgress(1));
            return MetadataGatheringResult.Skip(SourceId);
        }

        cancellationToken.ThrowIfCancellationRequested();
        input.Progress?.Report(new MediaProgress(0.7));

        byte[] bytes;
        try
        {
            bytes = preview.GetBytes();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is InvalidDataException or IOException or InvalidOperationException)
        {
            throw new IWorkThumbnailReadException(exception);
        }

        input.Progress?.Report(new MediaProgress(1));

        if (bytes.Length == 0 || bytes.Length > options.MaxPreviewBytes)
        {
            return MetadataGatheringResult.Skip(SourceId);
        }

        properties[KnownPropertyKeys.Thumbnail] = new MediaPreviewArtifact(mediaType, bytes);
        return MetadataGatheringResult.Success(SourceId);
    }
}
