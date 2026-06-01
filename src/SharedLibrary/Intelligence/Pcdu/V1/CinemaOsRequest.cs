// Bharat Cinema OS - Phase PCDU-4 - CinemaOsRequest.
//
// Signed PCDU citizen representing a single cinema-creation
// request from the operator / UPC / external API. This is the
// substrate-level handle every E1..E7 engine reads to know what
// to mint, perform, render.
//
// Payload schema tag: cinema.os.request.v1.
//
// Cross-binding contract:
//   * StoryCategory + NativityLane + OutputFormat + DimensionalStyle
//     are the 221-matrix coordinates locked at request time.
//   * Seed is the determinism anchor (everything downstream is
//     keyed on it).
//   * EmotionalMode is the operator's intent label.
//   * AudienceBand is the target audience policy pack hint.
//
// Reason-trace Ns = "rcos.cinema.request".

namespace SharedLibrary.Intelligence.Pcdu.V1;

using System.Globalization;
using System.Numerics;

public static class CinemaOsRequest
{
    public const string Ns = "rcos.cinema.request";
    public const string SchemaTag = "cinema.os.request.v1";

    public static PcduNode Mint(
        StoryCategory story,
        NativityLane nativity,
        OutputFormat format,
        DimensionalStyle dim,
        string emotionalMode,
        string audienceBand,
        long seed,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        if (!System.Enum.IsDefined(typeof(StoryCategory), story))
            throw new PcduMintFailedException("story", Ns + "|story-undefined|value=" + ((int)story).ToString(CultureInfo.InvariantCulture));
        if (!System.Enum.IsDefined(typeof(NativityLane), nativity))
            throw new PcduMintFailedException("nativity", Ns + "|nativity-undefined|value=" + ((int)nativity).ToString(CultureInfo.InvariantCulture));
        if (!System.Enum.IsDefined(typeof(OutputFormat), format))
            throw new PcduMintFailedException("format", Ns + "|format-undefined|value=" + ((int)format).ToString(CultureInfo.InvariantCulture));
        if (!System.Enum.IsDefined(typeof(DimensionalStyle), dim))
            throw new PcduMintFailedException("dim", Ns + "|dim-undefined|value=" + ((int)dim).ToString(CultureInfo.InvariantCulture));
        if (string.IsNullOrWhiteSpace(emotionalMode))
            throw new PcduMintFailedException("emotional-mode", Ns + "|emotional-mode-empty");
        if (string.IsNullOrWhiteSpace(audienceBand))
            throw new PcduMintFailedException("audience-band", Ns + "|audience-band-empty");

        var payload = "{"
            + "\"schema\":\"" + SchemaTag + "\","
            + "\"story\":\"" + story + "\","
            + "\"nativity\":\"" + nativity + "\","
            + "\"format\":\"" + format + "\","
            + "\"dim\":\"" + dim + "\","
            + "\"emotionalMode\":\"" + Escape(emotionalMode) + "\","
            + "\"audienceBand\":\"" + Escape(audienceBand) + "\","
            + "\"seed\":" + seed.ToString(CultureInfo.InvariantCulture)
            + "}";

        var reasonTail = $"story={story}|nativity={nativity}|format={format}|dim={dim}|seed={seed.ToString(CultureInfo.InvariantCulture)}";
        return PcduSigner.Mint(
            PcduKind.Memory, // request is a Memory node-kind seed
            System.Array.Empty<string>(),
            payload,
            reasonTail,
            d, eExp, n);
    }

    private static string Escape(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (var c in s)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"':  sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.ToString();
    }
}
