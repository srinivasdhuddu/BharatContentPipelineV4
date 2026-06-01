// Bharat Cinema OS - Phase PCDU-3 - T7AssetBundleToPcdu.
//
// Migrates the M2 signed T7AssetBundleReceipt into PCDU citizens:
//   * KindKrishna       -> PcduNode<Character>
//   * KindArjuna        -> PcduNode<Character>
//   * KindKurukshetra   -> PcduNode<World>
//
// Strictly ADDITIVE — the existing T7AssetBundleReceipt remains the
// source of truth for the M2 manifest leg. This bridge only emits
// PCDU citizens whose payload-canonical JSON references back to the
// T7AssetEntry (path + size + hash) so the PCDU node and the M2
// receipt are cross-bound by content (hash).
//
// PCDU node payload schemas:
//   cinema.asset.t7.character.v1
//   cinema.asset.t7.world.v1
//
// Reason-trace Ns = "rcos.pcdu.asset.t7".

namespace SharedLibrary.Intelligence.Pcdu.V1;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using SharedLibrary.Intelligence.Asset.V1;

public sealed class T7BridgeException : Exception
{
    public T7BridgeException(string reason) : base(reason) { }
}

public static class T7AssetBundleToPcdu
{
    public const string Ns = "rcos.pcdu.asset.t7";

    public const string CharacterSchema = "cinema.asset.t7.character.v1";
    public const string WorldSchema     = "cinema.asset.t7.world.v1";

    public sealed record Bridge(
        PcduNode Krishna,
        PcduNode Arjuna,
        PcduNode Kurukshetra);

    public static Bridge Mint(
        T7AssetBundleReceipt receipt,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);

        T7AssetEntry? krishna = null;
        T7AssetEntry? arjuna = null;
        T7AssetEntry? kurukshetra = null;

        foreach (var e in receipt.Entries)
        {
            if (e.Kind == T7AssetEntry.KindKrishna) krishna = e;
            else if (e.Kind == T7AssetEntry.KindArjuna) arjuna = e;
            else if (e.Kind == T7AssetEntry.KindKurukshetra) kurukshetra = e;
        }

        if (krishna is null) throw new T7BridgeException($"{Ns}|missing-kind|kind={T7AssetEntry.KindKrishna}");
        if (arjuna is null) throw new T7BridgeException($"{Ns}|missing-kind|kind={T7AssetEntry.KindArjuna}");
        if (kurukshetra is null) throw new T7BridgeException($"{Ns}|missing-kind|kind={T7AssetEntry.KindKurukshetra}");

        var k = PcduSigner.Mint(
            PcduKind.Character,
            Array.Empty<string>(),
            CharacterPayload(krishna),
            $"krishna|hash={krishna.HashBlake2b}",
            d, eExp, n);

        var a = PcduSigner.Mint(
            PcduKind.Character,
            Array.Empty<string>(),
            CharacterPayload(arjuna),
            $"arjuna|hash={arjuna.HashBlake2b}",
            d, eExp, n);

        var w = PcduSigner.Mint(
            PcduKind.World,
            Array.Empty<string>(),
            WorldPayload(kurukshetra),
            $"kurukshetra|hash={kurukshetra.HashBlake2b}",
            d, eExp, n);

        return new Bridge(Krishna: k, Arjuna: a, Kurukshetra: w);
    }

    private static string CharacterPayload(T7AssetEntry entry)
        => "{"
            + "\"schema\":\"" + CharacterSchema + "\","
            + "\"kind\":\"" + Json(entry.Kind) + "\","
            + "\"path\":\"" + Json(entry.RelativePath) + "\","
            + "\"sizeBytes\":" + entry.SizeBytes.ToString(CultureInfo.InvariantCulture) + ","
            + "\"hashBlake2b\":\"" + Json(entry.HashBlake2b) + "\""
            + "}";

    private static string WorldPayload(T7AssetEntry entry)
        => "{"
            + "\"schema\":\"" + WorldSchema + "\","
            + "\"kind\":\"" + Json(entry.Kind) + "\","
            + "\"path\":\"" + Json(entry.RelativePath) + "\","
            + "\"sizeBytes\":" + entry.SizeBytes.ToString(CultureInfo.InvariantCulture) + ","
            + "\"hashBlake2b\":\"" + Json(entry.HashBlake2b) + "\""
            + "}";

    private static string Json(string s)
    {
        // Defensive escape for the small set of characters our
        // T7 asset entries can contain (paths, kind tokens, hex).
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
