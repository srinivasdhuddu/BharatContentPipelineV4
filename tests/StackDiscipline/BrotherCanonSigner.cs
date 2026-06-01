// Bharat Cinema OS — brother-canon signer for A39/A40/A41/A42 unsigned manifests.
//
// Run as a normal xUnit test under env flag RUN_BROTHER_CANON_SIGNER=1.
// Walks the four canon files, recomputes Blake2b-256 over canonical JSON
// with the two signature fields blanked, then signs with the charter
// fixture triple (D=2753, E=17, N=3233) and writes the values back.
//
// This is *not* a production secret. The fixture triple is shipped in
// CharterTripleKeyProvider (already in SharedLibrary); production keys
// inject the operator triple via env at deploy time.
//
// Reason-trace Ns = "cinema.stack.brother-canon.signer".

namespace StackDiscipline.BrotherCanon;

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using FluentAssertions;
using Xunit;

public sealed class BrotherCanonSigner
{
    public const string Ns = "cinema.stack.brother-canon.signer";
    public const string EnvFlag = "RUN_BROTHER_CANON_SIGNER";

    public static readonly BigInteger D = new(2753);
    public static readonly BigInteger E = new(17);
    public static readonly BigInteger N = new(3233);

    private static readonly string[] Targets =
    {
        Path.Combine(StackPaths.MyBrotherMemory, "be-coverage-v0",        "be-coverage-matrix.json"),
        Path.Combine(StackPaths.MyBrotherMemory, "stack-ssot-v0",         "stack-manifest.json"),
        Path.Combine(StackPaths.MyBrotherMemory, "sqlserver-contract-v0", "contract.json"),
        Path.Combine(StackPaths.MyBrotherMemory, "hard-exclusions-v0",    "exclusion-list.json")
    };

    [Fact(DisplayName = "BCS-1 sign all four brother-canon manifests with charter fixture triple")]
    public void Sign_All_Canon_Files()
    {
        if (Environment.GetEnvironmentVariable(EnvFlag) != "1") return;

        foreach (var path in Targets)
        {
            File.Exists(path).Should().BeTrue($"{Ns}.canon-missing|{path}");

            // Step 1 — compute hash over canon with signatures blanked.
            var hashHex = StackCanonReader.ComputeCanonHash(path);

            // Step 2 — textbook RSA sign: sig = (hashInt mod n)^d mod n.
            var hashBytes = Convert.FromHexString(hashHex);
            Array.Reverse(hashBytes);
            var hashInt = new BigInteger(hashBytes, isUnsigned: true);
            var msg     = BigInteger.Remainder(hashInt, N);
            var sig     = BigInteger.ModPow(msg, D, N);

            // Step 3 — write the two fields back into the file.
            var json = File.ReadAllText(path);
            json = ReplaceField(json, "manifestHashBlake2b",  hashHex);
            json = ReplaceField(json, "manifestSignatureRsa", sig.ToString());
            File.WriteAllText(path, json);

            // Step 4 — verify round-trip.
            StackCanonReader.VerifyCharterFixture(hashHex, sig.ToString())
                .Should().BeTrue($"{Ns}.round-trip-failed|{path}");
        }
    }

    private static string ReplaceField(string json, string fieldName, string newValue)
    {
        // Naive but deterministic: find "\"fieldName\":\s*\"...\"" and replace the inner literal.
        var pattern = new System.Text.RegularExpressions.Regex(
            $"\"{fieldName}\"\\s*:\\s*\"[^\"]*\"");
        return pattern.Replace(json, $"\"{fieldName}\": \"{newValue}\"");
    }
}
