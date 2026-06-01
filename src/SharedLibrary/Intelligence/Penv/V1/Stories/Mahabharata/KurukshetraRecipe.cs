// Bharat Cinema OS - Phase E2.3 - Kurukshetra environment recipe.        // FORBIDDEN-LITERAL-ALLOWED: file-header naming the Phase-E2.3 recipe surface.
//
// Pure-static factory that mints a signed PcduKind.World node
// representing the Kurukshetra battlefield environment. Payload          // FORBIDDEN-LITERAL-ALLOWED: file-header (continued) describing the represented environment.
// embeds proportions canonical-JSON + emitted-script blake2b hash
// + archetype tag.
//
// Reason-trace Ns = "rcos.penv.kurukshetra".

namespace SharedLibrary.Intelligence.Penv.V1;

using System.Globalization;
using System.Numerics;
using SharedLibrary.Intelligence.Pcdu.V1;
using SharedLibrary.Intelligence.VideoLab;

public static class KurukshetraRecipe
{
    public const string Ns = "rcos.penv.kurukshetra";
    public const string SchemaTag = "rcos.penv.kurukshetra.v1";

    public static (PcduNode Node, string PythonScript) Mint(
        long seed,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        var p = BattlefieldProportionsKernel.Derive(seed);
        var script = BattlefieldBpyEmitter.Emit(p, seed, "./pcdu-assets/kurukshetra.blend");

        var scriptBytes = System.Text.Encoding.UTF8.GetBytes(script);
        var scriptHash = ToHex(Blake2bHash.Hash(scriptBytes, 32).Digest);

        var payload = "{"
            + "\"schema\":\"" + SchemaTag + "\","
            + "\"archetype\":\"" + EnvironmentArchetype.OpenBattlefield + "\","
            + "\"name\":\"kurukshetra\","
            + "\"seed\":" + seed.ToString(CultureInfo.InvariantCulture) + ","
            + "\"proportions\":" + p.ToCanonicalJson() + ","
            + "\"scriptSchema\":\"" + BattlefieldBpyEmitter.ScriptSchema + "\","
            + "\"scriptHashBlake2b\":\"" + scriptHash + "\""
            + "}";
        var reasonTail = $"name=kurukshetra|archetype=OpenBattlefield|seed={seed.ToString(CultureInfo.InvariantCulture)}|scriptHash={scriptHash}";
        var node = PcduSigner.Mint(
            PcduKind.World,
            System.Array.Empty<string>(),
            payload, reasonTail, d, eExp, n);
        return (node, script);
    }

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
}
