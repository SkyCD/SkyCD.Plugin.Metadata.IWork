using SkyCD.SDK.Capabilities.Properties;
using System.Collections.Generic;
using System;
using System.Buffers.Binary;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using Xunit;
using SkyCD.Plugin.Metadata.IWork.Models;
using SkyCD.TestSupport;

namespace SkyCD.Plugin.Metadata.IWork.Tests;

public class IWorkPreviewPluginTests
{
    [Fact]
    public void Descriptor_ClaimsTheSameSourcesAndAnIdentityOnlySchema()
    {
        var descriptor = new IWorkPreviewPlugin();

        Assert.Equal([".pages", ".numbers", ".key"], descriptor.SupportedExtensions);
        Assert.Equal("skycd.iwork.preview", descriptor.OutputSchemaId);
        Assert.Equal(2, descriptor.OutputSchemaVersion);
        Assert.Equal(KnownPropertyKeys.Thumbnail, Assert.Single(descriptor.OutputPropertyKeys));
    }

    [Fact]
    public async Task EmbeddedPng_IsPublishedAsTheImageArtifact()
    {
        var preview = await PreviewAsync(IWorkFixtures.Build());

        var artifact = Assert.IsType<MediaPreviewArtifact>(preview);
        Assert.Equal("image/png", artifact.ContentType);
        Assert.Equal(IWorkFixtures.PreviewWidth, ReadPngWidth(artifact.Data.Span));
        Assert.Equal(IWorkFixtures.PreviewHeight, ReadPngHeight(artifact.Data.Span));
    }

    [Fact]
    public async Task EmbeddedJpeg_IsPublishedWithItsOwnContentType()
    {
        var preview = await PreviewAsync(IWorkFixtures.Build(new PackageOptions { JpegPreview = true }));

        var artifact = Assert.IsType<MediaPreviewArtifact>(preview);
        Assert.Equal("image/jpeg", artifact.ContentType);
        Assert.Equal(0xFF, artifact.Data.Span[0]);
        Assert.Equal(0xD8, artifact.Data.Span[1]);
    }

    [Fact]
    public async Task PackageWithoutAPreview_PublishesNoArtifacts()
    {
        var preview = await PreviewAsync(IWorkFixtures.Build(new PackageOptions { IncludePreview = false }));

        Assert.Null(preview);
    }

    [Fact]
    public async Task ProtectedPackage_PublishesNoArtifacts()
    {
        var preview = await PreviewAsync(IWorkFixtures.Build(new PackageOptions { PasswordProtected = true }));

        Assert.Null(preview);
    }

    [Fact]
    public async Task ThumbnailAboveThePluginBudget_IsNotPublished()
    {
        var preview = await PreviewAsync(
            IWorkFixtures.Build(),
            new IWorkPluginOptions(maxPreviewBytes: 64));

        Assert.Null(preview);
    }

    [Fact]
    public async Task CancelledToken_StopsBeforeReadingTheSource()
    {
        var package = IWorkFixtures.Build();
        var source = new ByteArrayMetadataStream(package);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GetPreviewAsync(new IWorkPreviewPlugin(), ".pages", "application/x-iwork-pages-sffpages", source, null, cancelled.Token));

        Assert.Equal(0, source.ChargedBytes);
    }

    private static Task<MediaPreviewArtifact?> PreviewAsync(byte[] package, IWorkPluginOptions? options = null) =>
        GetPreviewAsync(new IWorkPreviewPlugin(options ?? IWorkPluginOptions.Default), ".pages", "application/x-iwork-pages-sffpages", new ByteArrayMetadataStream(package), null, CancellationToken.None);

    private static int ReadPngWidth(ReadOnlySpan<byte> png) => BinaryPrimitives.ReadInt32BigEndian(png[16..20]);

    private static int ReadPngHeight(ReadOnlySpan<byte> png) => BinaryPrimitives.ReadInt32BigEndian(png[20..24]);

    private static async Task<MediaPreviewArtifact?> GetPreviewAsync(IWorkPreviewPlugin gatherer, string extension,
        string? contentType, ByteArrayMetadataStream source, IProgress<MediaProgress>? progress, CancellationToken token)
    {
        var properties = await IWorkMetadataPluginTests.GatherAsync(gatherer, extension, contentType, source, progress, token);
        return properties.GetValueOrDefault(KnownPropertyKeys.Thumbnail) as MediaPreviewArtifact;
    }

}
