using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.IWork.Exceptions;

namespace SkyCD.Plugin.Metadata.IWork.Parsing;

/// <summary>
/// Reads a bounded source into memory before any ZIP reader sees it.
/// </summary>
/// <remarks>
/// The plugin only ever holds bytes and never a path, so an iWork package cannot make it follow an external
/// reference. Reading in one pass also keeps the host's budget accounting simple: the charge equals the
/// document size, once.
/// </remarks>
internal static class IWorkSourceReader
{
    private const int ChunkBytes = 256 * 1024;

    public static async Task<byte[]> ReadAllAsync(
        MetadataGatheringInput input,
        IDictionary<string, object> properties,
        long maxSourceBytes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var source = input.Stream;
        var length = source.CanSeek ? source.Length :
            properties.TryGetValue("Length", out var value) && value is long knownLength ? knownLength : (long?)null;
        var limit = Math.Min(maxSourceBytes, int.MaxValue);
        if (length > limit)
            throw new IWorkSourceTooLargeException(length.Value, maxSourceBytes);

        byte[] bytes;
        if (length is >= 0)
        {
            bytes = new byte[length.Value];
            try
            {
                await source.ReadExactlyAsync(bytes, cancellationToken).ConfigureAwait(false);
            }
            catch (EndOfStreamException exception)
            {
                throw new IWorkDecodeException("the source ended before its reported length", exception);
            }
        }
        else
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[(int)Math.Min(ChunkBytes, limit + 1)];
            while (true)
            {
                var count = (int)Math.Min(chunk.Length, limit - buffer.Length + 1);
                var read = await source.ReadAsync(chunk.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                    break;
                if (read > limit - buffer.Length)
                    throw new IWorkSourceTooLargeException(buffer.Length + read, maxSourceBytes);

                buffer.Write(chunk, 0, read);
            }

            bytes = buffer.ToArray();
        }

        if (bytes.Length == 0)
            throw new IWorkDecodeException("the source is empty");

        if (bytes.Length < 4 || !StartsWithZipMagic(bytes))
        {
            // A modern iWork document is always a ZIP package, even when it is password protected: the
            // protection encrypts member payloads rather than the container. Anything else is damage.
            throw new IWorkDecodeException("the source does not start with a ZIP container header");
        }

        return bytes;
    }

    private static bool StartsWithZipMagic(byte[] data) =>
        data[0] == (byte)'P' && data[1] == (byte)'K' &&
        (data[2] == 0x03 && data[3] == 0x04
            || data[2] == 0x05 && data[3] == 0x06
            || data[2] == 0x07 && data[3] == 0x08);
}
