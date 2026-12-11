using SkyCD.SDK.Capabilities.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OfficeIMO.IWork;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.IWork.Models;
using SkyCD.Plugin.Metadata.IWork.Parsing;

namespace SkyCD.Plugin.Metadata.IWork;

/// <summary>
/// Extracts document metadata from modern Apple iWork (Pages, Numbers and Keynote) packages without altering
/// them.
/// </summary>
/// <remarks>
/// Plain metadata members are read directly, while the bounded OfficeIMO source reader parses the component
/// archive for the application kind, the producer build history and the embedded previews. A protected
/// package is not parsed because its members are encrypted; only its plain metadata is catalogued and no
/// credential is requested, guessed or stored. Fields the package does not carry are omitted rather than
/// published as empty values, so "unknown" stays distinguishable from "none".
/// </remarks>
public sealed class IWorkMetadataPlugin : IMetadataGatherer
{
    public string SourceId => OutputSchemaId;
    public string DisplayName => "I Work Metadata";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.File;
    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input,
        IDictionary<string, object> properties) => input.FileName is not null;

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    private const string PropertiesPlist = "Metadata/Properties.plist";
    private const string DocumentIdentifierEntry = "Metadata/DocumentIdentifier";

    private readonly IWorkPluginOptions options;

    public IWorkMetadataPlugin()
        : this(IWorkPluginOptions.Default)
    {
    }

    public IWorkMetadataPlugin(IWorkPluginOptions options)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public string OutputSchemaId => IWorkSchema.MetadataSchemaId;
    public int OutputSchemaVersion => IWorkSchema.MetadataSchemaVersion;
    public IReadOnlyList<string> OutputPropertyKeys => IWorkSchema.MetadataPropertyKeys;
    public IReadOnlyDictionary<string, string>? OutputUnits => IWorkSchema.MetadataUnits;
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

        var contentType = properties.TryGetValue(KnownPropertyKeys.MimeType, out var value) ? value as string : null;
        var documentType = ResolveDocumentType(input.FileExtension, contentType, package, document);
        properties[IWorkSchema.Container] = "iwork";
        properties[IWorkSchema.IsPasswordProtected] = package.IsPasswordProtected;
        properties[IWorkSchema.IwaComponentCount] = CountIndexComponents(package);
        properties[IWorkSchema.DataAssetCount] = CountDataAssets(package);
        properties[IWorkSchema.HasPreview] = HasPreview(package, document);
        AddText(properties, IWorkSchema.DocumentType, documentType);

        var documentProperties = ReadDictionary(package, PropertiesPlist);
        AddProperties(properties, documentProperties);
        AddProducerBuild(properties, document);
        AddDocumentIdentifier(properties, package, documentProperties);

        cancellationToken.ThrowIfCancellationRequested();
        input.Progress?.Report(new MediaProgress(0.7));

        AddPreviewDimensions(properties, document);
        AddSlideCount(properties, documentType, package, document, cancellationToken);

        input.Progress?.Report(new MediaProgress(1));
        return MetadataGatheringResult.Success(SourceId);
    }

    private static string? ResolveDocumentType(
        string? extension,
        string? contentType,
        IWorkPackage package,
        IWorkSourceDocument? document)
    {
        // The parsed component archive identifies the application even when the source is mislabelled.
        var detected = document?.Kind switch
        {
            IWorkDocumentKind.Pages => "pages",
            IWorkDocumentKind.Numbers => "numbers",
            IWorkDocumentKind.Keynote => "keynote",
            _ => null
        };
        if (detected is not null)
        {
            return detected;
        }

        var byExtension = extension switch
        {
            "pages" => "pages",
            "numbers" => "numbers",
            "key" => "keynote",
            _ => null
        };
        if (byExtension is not null)
        {
            return byExtension;
        }

        var byContentType = contentType?.ToLowerInvariant() switch
        {
            "application/x-iwork-pages-sffpages" => "pages",
            "application/x-iwork-numbers-sffnumbers" => "numbers",
            "application/x-iwork-keynote-sffkey" => "keynote",
            _ => null
        };
        if (byContentType is not null)
        {
            return byContentType;
        }

        // A protected, mislabelled source: only the plain inventory is available, so the component names are
        // the same evidence Apple's applications leave for the Keynote and Numbers roots.
        if (package.IndexEntryNames.Any(name =>
                IsComponent(name, "Index/Slide") || IsComponent(name, "Index/TemplateSlide")))
        {
            return "keynote";
        }

        return package.IndexEntryNames.Any(name =>
            name.StartsWith("Index/Tables/", StringComparison.OrdinalIgnoreCase))
            ? "numbers"
            : null;
    }

    private static long CountIndexComponents(IWorkPackage package) =>
        package.IndexEntryNames.Count(name => name.EndsWith(".iwa", StringComparison.OrdinalIgnoreCase));

    private static long CountDataAssets(IWorkPackage package) =>
        package.EntryNames.Count(name => name.StartsWith("Data/", StringComparison.OrdinalIgnoreCase));

    private static bool HasPreview(IWorkPackage package, IWorkSourceDocument? document) => document is not null
        ? document.Previews.Count > 0
        : package.EntryNames.Any(IsPreviewEntry);

    private static bool IsPreviewEntry(string name)
    {
        if (name.Contains('/'))
        {
            return false;
        }

        return string.Equals(name, "preview.jpg", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "preview.jpeg", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "preview.png", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("preview-", StringComparison.OrdinalIgnoreCase);
    }

    private static long CountSlides(IWorkPackage package) =>
        package.IndexEntryNames.Count(name => IsComponent(name, "Index/Slide"));

    private static bool IsComponent(string name, string prefix)
    {
        if (string.Equals(name, prefix + ".iwa", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var suffix = name[prefix.Length..];
        return !suffix.Contains('/') &&
               suffix.EndsWith(".iwa", StringComparison.OrdinalIgnoreCase) &&
               (suffix.StartsWith('-') || (suffix.Length > 0 && char.IsAsciiDigit(suffix[0])));
    }

    private void AddProperties(IDictionary<string, object> values, PlistDictionary? properties)
    {
        AddText(values, IWorkSchema.FormatVersion, properties.GetString("fileFormatVersion"));
        AddText(values, IWorkSchema.Language, properties.GetString("language"));
        AddText(values, IWorkSchema.Locale, properties.GetString("locale"));
        AddBoolean(values, IWorkSchema.IsMultiPage, properties.GetBoolean("isMultiPage"));
        AddBoolean(values, IWorkSchema.HasExternalData,
            properties.GetBoolean("hasExternalReferenceOrMissingOrUnmaterializedRemoteData"));
    }

    private static void AddProducerBuild(IDictionary<string, object> values, IWorkSourceDocument? document)
    {
        // A protected package stores this member encrypted, and the reader never runs for it.
        if (document is null)
        {
            return;
        }

        AddText(values, IWorkSchema.ProducerBuild, LatestProducerBuild(document.BuildVersions));
    }

    private void AddDocumentIdentifier(
        IDictionary<string, object> values,
        IWorkPackage package,
        PlistDictionary? properties)
    {
        var identifier = NormalizeIdentifier(ReadIdentifierEntry(package))
                         ?? NormalizeIdentifier(properties.GetString("documentUUID"));
        AddText(values, IWorkSchema.DocumentIdentifier, identifier);
    }

    private static void AddPreviewDimensions(IDictionary<string, object> values, IWorkSourceDocument? document)
    {
        var preview = document?.PreferredRasterPreview;
        if (preview?.PixelWidth is not { } width || preview.PixelHeight is not { } height)
        {
            return;
        }

        values[IWorkSchema.PreviewWidth] = width;
        values[IWorkSchema.PreviewHeight] = height;
    }

    private static void AddSlideCount(
        IDictionary<string, object> values,
        string? documentType,
        IWorkPackage package,
        IWorkSourceDocument? document,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(documentType, "keynote", StringComparison.Ordinal))
        {
            return;
        }

        if (document is not null)
        {
            try
            {
                var slides = document.ReadKeynote().Slides.Count;
                values[IWorkSchema.SlideCount] = slides;
                return;
            }
            catch (InvalidDataException)
            {
                // Only projection limits surface this way; the component inventory below still describes the
                // package in that case.
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (package.IsPasswordProtected)
        {
            // Encrypted slide components cannot be counted, and a zero count would claim the deck has none.
            return;
        }

        var components = CountSlides(package);
        if (components > 0)
        {
            values[IWorkSchema.SlideCount] = components;
        }
    }

    private byte[]? ReadEntry(IWorkPackage package, string name) =>
        package.TryReadEntry(name, options.MaxMetadataBytes);

    private string? ReadIdentifierEntry(IWorkPackage package)
    {
        var bytes = ReadEntry(package, DocumentIdentifierEntry);
        return bytes is null ? null : Encoding.UTF8.GetString(bytes);
    }

    private PlistDictionary? ReadDictionary(IWorkPackage package, string name) =>
        IWorkPlist.TryReadDictionary(ReadEntry(package, name) ?? []);

    private static string? LatestProducerBuild(IReadOnlyList<string> builds)
    {
        for (var index = builds.Count - 1; index >= 0; index--)
        {
            var candidate = builds[index];
            if (!string.IsNullOrWhiteSpace(candidate) &&
                !candidate.TrimStart().StartsWith("Template:", StringComparison.Ordinal))
            {
                return candidate.Trim();
            }
        }

        return null;
    }

    private static string? NormalizeIdentifier(string? text) =>
        !string.IsNullOrWhiteSpace(text) && Guid.TryParse(text.Trim(), out var identifier)
            ? identifier.ToString("D")
            : null;

    private static void AddText(IDictionary<string, object> values, string key, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            values[key] = text.Trim();
        }
    }

    private static void AddBoolean(IDictionary<string, object> values, string key, bool? value)
    {
        if (value is { } present)
        {
            values[key] = present;
        }
    }
}
