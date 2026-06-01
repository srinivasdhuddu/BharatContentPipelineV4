// Phase A5 — deterministic placeholder asset payload.
//
// Produces a tagged text envelope ("BCP-ASSET-STUB\n") that announces
// itself as a stub so reviewers cannot mistake it for a real GLB/HDRI.
// Bytes are derived solely from the descriptor inputs => same inputs,
// same bytes, same hash, forever.

using System.Globalization;
using System.Text;

namespace SharedLibrary.Intelligence.Runtime.Asset.V1;

public static class DeterministicPlaceholderAsset
{
    public const string EnvelopeTag = "BCP-ASSET-STUB";

    public static byte[] Build(string assetId, AssetKind kind, string name, string format, string licenseTag, string sourceUri)
    {
        _ = CultureInfo.InvariantCulture; // reserved for future numeric padding
        var sb = new StringBuilder();
        sb.Append(EnvelopeTag).Append('\n');
        sb.Append("assetId=").Append(assetId).Append('\n');
        sb.Append("kind=").Append(kind.ToString()).Append('\n');
        sb.Append("name=").Append(name).Append('\n');
        sb.Append("format=").Append(format).Append('\n');
        sb.Append("licenseTag=").Append(licenseTag).Append('\n');
        sb.Append("sourceUri=").Append(sourceUri).Append('\n');
        // Pad to a stable length per kind so byte sizes differ across kinds
        // but are deterministic per (kind,name).
        int pad = kind switch
        {
            AssetKind.Character   => 1024,
            AssetKind.Environment => 2048,
            AssetKind.Prop        => 512,
            _                     => 256,
        };
        int currentLen = Encoding.UTF8.GetByteCount(sb.ToString());
        if (currentLen < pad)
        {
            int need = pad - currentLen - 5; // "pad=" + "\n"
            sb.Append("pad=");
            // deterministic A-Z filler seeded by (assetId,name)
            unchecked
            {
                int seed = 0;
                foreach (var c in assetId) seed = seed * 131 + c;
                foreach (var c in name)    seed = seed * 131 + c;
                for (int i = 0; i < need; i++)
                {
                    int v = (seed + i * 17) & 0x7FFFFFFF;
                    sb.Append((char)('A' + v % 26));
                }
            }
            sb.Append('\n');
        }
        return Encoding.UTF8.GetBytes(sb.ToString());
    }
}
