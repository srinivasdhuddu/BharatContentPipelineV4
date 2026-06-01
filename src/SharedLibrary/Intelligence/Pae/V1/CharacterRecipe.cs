// Bharat Cinema OS - Phase E1.3 - CharacterRecipe.
//
// Pure-static factory that takes proportions + emitted Python
// script and mints a signed PCDU Character node. The node's
// payload contains:
//   * archetype kind name,
//   * proportions canonical-JSON,
//   * emitted Python script Blake2b-256 hash,
//   * shape-key catalog schema tag,
//   * material slot hint (skin tone label, costume label,
//     attachment hint), used by downstream texturing/costume kits.
//
// The actual .blend artefact is produced at the V1 visual gate by
// piping the Python through real Blender; its bytes hash is
// stored in a child RenderArtifact node, never in the recipe.
//
// Reason-trace Ns = "rcos.pae.character".

namespace SharedLibrary.Intelligence.Pae.V1;

using System.Globalization;
using System.Numerics;
using SharedLibrary.Intelligence.Pcdu.V1;
using SharedLibrary.Intelligence.VideoLab; // Blake2bHash

public sealed record CharacterRecipeInput(
    string Name,                  // "hero", "companion"
    ArchetypeKind Archetype,      // Humanoid
    long Seed,                    // determinism anchor
    string SkinToneLabel,         // "deep-blue", "warrior-bronze"
    string CostumeLabel,          // "feathered-crown-prince", "warrior-bow-bearer"
    string AttachmentHint);       // "feather-crown", "bow-of-the-companion"

public static class CharacterRecipe
{
    public const string Ns = "rcos.pae.character";
    public const string SchemaTag = "rcos.pae.character.v1";

    public static (PcduNode Node, string PythonScript) Mint(
        CharacterRecipeInput input,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (input is null)
            throw new PcduMintFailedException("input", Ns + "|input-null");
        if (string.IsNullOrWhiteSpace(input.Name))
            throw new PcduMintFailedException("name", Ns + "|name-empty");
        if (input.Archetype != ArchetypeKind.Humanoid)
            throw new PcduMintFailedException("archetype", Ns + "|archetype-only-humanoid-in-e1|got=" + input.Archetype);
        if (string.IsNullOrWhiteSpace(input.SkinToneLabel))
            throw new PcduMintFailedException("skin-tone", Ns + "|skin-tone-empty");
        if (string.IsNullOrWhiteSpace(input.CostumeLabel))
            throw new PcduMintFailedException("costume", Ns + "|costume-empty");
        if (string.IsNullOrWhiteSpace(input.AttachmentHint))
            throw new PcduMintFailedException("attachment", Ns + "|attachment-empty");

        var proportions = HumanoidProportionsKernel.Derive(input.Seed);
        var script = HumanoidBmeshEmitter.Emit(
            proportions,
            input.Seed,
            "./pcdu-assets/" + input.Name + ".blend");

        var scriptBytes = System.Text.Encoding.UTF8.GetBytes(script);
        var scriptHashHex = ToHex(Blake2bHash.Hash(scriptBytes, 32).Digest);

        var payload = "{"
            + "\"schema\":\"" + SchemaTag + "\","
            + "\"name\":\"" + Escape(input.Name) + "\","
            + "\"archetype\":\"" + input.Archetype + "\","
            + "\"seed\":" + input.Seed.ToString(CultureInfo.InvariantCulture) + ","
            + "\"proportions\":" + proportions.ToCanonicalJson() + ","
            + "\"scriptSchema\":\"" + HumanoidBmeshEmitter.ScriptSchema + "\","
            + "\"scriptHashBlake2b\":\"" + scriptHashHex + "\","
            + "\"shapeKeySchema\":\"" + HumanoidShapeKeyCatalog.Schema + "\","
            + "\"skinTone\":\"" + Escape(input.SkinToneLabel) + "\","
            + "\"costume\":\"" + Escape(input.CostumeLabel) + "\","
            + "\"attachment\":\"" + Escape(input.AttachmentHint) + "\""
            + "}";

        var reasonTail = $"name={input.Name}|archetype={input.Archetype}|seed={input.Seed.ToString(CultureInfo.InvariantCulture)}|scriptHash={scriptHashHex}";
        var node = PcduSigner.Mint(
            PcduKind.Character,
            System.Array.Empty<string>(),
            payload,
            reasonTail,
            d, eExp, n);
        return (node, script);
    }

    // P-CLEAN S9: static factory methods for pilot characters were
    // removed. Hard-coded pilot character recipes belong in the N18 Phase U
    // `CharacterRegistry` (signed data registry), not as compile-time C#
    // factory methods on the universal `CharacterRecipe` primitive.
    // Constructing a CharacterRecipeInput directly from N18 registry rows
    // is the universal-substrate replacement.

    private static string ToHex(byte[] b)
    {
        var c = new char[b.Length * 2];
        const string h = "0123456789abcdef";
        for (int i = 0; i < b.Length; i++)
        {
            c[i*2]   = h[b[i] >> 4];
            c[i*2+1] = h[b[i] & 0xF];
        }
        return new string(c);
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
