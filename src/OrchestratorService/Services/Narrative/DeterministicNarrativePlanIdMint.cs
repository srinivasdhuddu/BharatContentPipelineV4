using System;
using System.Security.Cryptography;
using System.Text;

namespace OrchestratorService.Services.Narrative;

/// <summary>
/// Default <see cref="INarrativePlanIdMint"/> — RFC 4122 Version-5 (SHA-1
/// namespace-derived) UUID over a fixed BNOS namespace and the canonical
/// <c>jobId|planId</c> name string.
///
/// <para>
/// The namespace Guid is a pinned constant private to BNOS — it MUST NOT
/// change once any trace has been written, because rotating it would
/// re-key every previously-published row. If a future scheme change is
/// ever needed, introduce a sibling mint with a NEW namespace; never edit
/// the existing one.
/// </para>
///
/// <para>
/// Pure / deterministic / no IO — registered as a Singleton.
/// Honours §I-2 / §I-4 (no clock, no random, no shared mutable state).
/// </para>
/// </summary>
public sealed class DeterministicNarrativePlanIdMint : INarrativePlanIdMint
{
    /// <summary>
    /// Pinned BNOS namespace for NarrativePlanId derivation. DO NOT MUTATE.
    /// (Generated once for this purpose; collision probability with any
    /// pre-existing namespace is negligible.)
    /// </summary>
    public static readonly Guid Namespace =
        new("bb7e2c01-7a44-4f34-8e90-9a3c1a6d47b2");

    public Guid Mint(Guid jobId, string planId)
    {
        if (string.IsNullOrWhiteSpace(planId))
            throw new ArgumentException("planId is required.", nameof(planId));

        // Canonical name: "<jobId-D>|<planId-trimmed>". The "D" format ("00000000-0000-0000-0000-000000000000")
        // is stable for Guid.Empty and all real Guids, so the encoding is bit-identical across processes.
        var name = jobId.ToString("D") + "|" + planId.Trim();
        return MakeV5(Namespace, name);
    }

    /// <summary>
    /// RFC 4122 §4.3 — namespace-derived UUID using SHA-1.
    /// Produces a Guid where bytes 6 and 8 are masked to encode
    /// version=5 and variant=RFC4122.
    /// </summary>
    private static Guid MakeV5(Guid namespaceId, string name)
    {
        // Convert the namespace Guid to network-order (big-endian) bytes
        // (Guid.ToByteArray returns mixed-endian per Microsoft layout).
        var nsBytes = namespaceId.ToByteArray();
        SwapToNetworkOrder(nsBytes);

        var nameBytes = Encoding.UTF8.GetBytes(name);

        var input = new byte[nsBytes.Length + nameBytes.Length];
        Buffer.BlockCopy(nsBytes,   0, input, 0,             nsBytes.Length);
        Buffer.BlockCopy(nameBytes, 0, input, nsBytes.Length, nameBytes.Length);

        Span<byte> hash = stackalloc byte[20];
        SHA1.HashData(input, hash);

        // Take the first 16 bytes for the Guid.
        var output = new byte[16];
        hash.Slice(0, 16).CopyTo(output);

        // Set version (5) and variant (RFC 4122) bits.
        output[6] = (byte)((output[6] & 0x0F) | 0x50); // version = 5
        output[8] = (byte)((output[8] & 0x3F) | 0x80); // variant = RFC 4122

        // Convert back to mixed-endian Guid layout.
        SwapToNetworkOrder(output);
        return new Guid(output);
    }

    private static void SwapToNetworkOrder(byte[] bytes)
    {
        // Bytes 0..3, 4..5, 6..7 are stored little-endian by .NET Guid layout.
        (bytes[0], bytes[3]) = (bytes[3], bytes[0]);
        (bytes[1], bytes[2]) = (bytes[2], bytes[1]);
        (bytes[4], bytes[5]) = (bytes[5], bytes[4]);
        (bytes[6], bytes[7]) = (bytes[7], bytes[6]);
    }
}
