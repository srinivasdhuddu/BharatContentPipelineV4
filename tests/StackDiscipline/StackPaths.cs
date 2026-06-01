// Bharat Cinema OS — Stack-Discipline Test Suite
//
// Shared infrastructure for the four sibling gates A39/A40/A41/A42.
// Pure-static helpers; no external state; deterministic.
//
// Ns = "cinema.stack.discipline".

namespace StackDiscipline;

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

public static class StackPaths
{
    public static string RepoRoot
    {
        get
        {
            // Walk up until we see the .slnx file at the repo root.
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
                dir = dir.Parent;
            if (dir is null)
                throw new InvalidOperationException(
                    "cinema.stack.discipline.repo-root-not-found");
            return dir.FullName;
        }
    }

    public static string MyBrotherMemory => Path.Combine(RepoRoot, "src", "MyBrotherMemory");
    public static string AimDir          => Path.Combine(RepoRoot, "BharatCinemaOSAIM");
    public static string DockerCompose   => Path.Combine(RepoRoot, "docker-compose.yml");
    public static string SrcDir          => Path.Combine(RepoRoot, "src");
}

public static class StackCanonReader
{
    public const string PendingMarker = "PENDING_SIGNER_TOOL";

    public static JsonDocument Load(string absolutePath)
    {
        if (!File.Exists(absolutePath))
            throw new InvalidOperationException(
                $"cinema.stack.discipline.canon-missing|{absolutePath}");
        var bytes = File.ReadAllBytes(absolutePath);
        return JsonDocument.Parse(bytes);
    }

    /// <summary>
    /// Returns (isSigned, hashHex, sigHex). Unsigned canon (either field
    /// equals <see cref="PendingMarker"/>) is detected here so gates can
    /// fail-closed with reason <c>frozen.no-manifest</c> instead of running
    /// rule logic against an untrusted file.
    /// </summary>
    public static (bool isSigned, string hashHex, string sigHex) ReadSignature(JsonDocument doc)
    {
        var root = doc.RootElement;
        var hash = root.TryGetProperty("manifestHashBlake2b", out var h) ? h.GetString() ?? "" : "";
        var sig  = root.TryGetProperty("manifestSignatureRsa", out var s) ? s.GetString() ?? "" : "";
        var signed = hash != PendingMarker && sig != PendingMarker
                  && !string.IsNullOrWhiteSpace(hash) && !string.IsNullOrWhiteSpace(sig);
        return (signed, hash, sig);
    }

    /// <summary>
    /// Recomputes Blake2b-256 hex over canonical JSON of the canon document
    /// with the two signature fields blanked. Mirrors PcduSigner.CanonicalHash.
    /// </summary>
    public static string ComputeCanonHash(string absolutePath)
    {
        using var doc = Load(absolutePath);
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            WriteCanonical(w, doc.RootElement, blankSignatures: true);
        }
        var hash = Blake2bHash.Hash(ms.ToArray(), 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>
    /// Textbook RSA verify against the charter fixture triple
    /// (D=2753, E=17, N=3233). Returns true iff <paramref name="sigHex"/>^E mod N
    /// equals BigInteger(<paramref name="hashHex"/>) mod N.
    /// </summary>
    public static bool VerifyCharterFixture(string hashHex, string sigHex)
    {
        if (string.IsNullOrWhiteSpace(hashHex) || string.IsNullOrWhiteSpace(sigHex))
            return false;
        try
        {
            var n = new BigInteger(3233);
            var e = new BigInteger(17);
            var hashBytes = Convert.FromHexString(hashHex);
            // BigInteger expects little-endian, the hash is big-endian hex.
            Array.Reverse(hashBytes);
            var hashInt = new BigInteger(hashBytes, isUnsigned: true);
            var msg     = BigInteger.Remainder(hashInt, n);
            var sig     = BigInteger.Parse(sigHex);
            var recover = BigInteger.ModPow(sig, e, n);
            return recover == msg;
        }
        catch
        {
            return false;
        }
    }

    private static void WriteCanonical(Utf8JsonWriter w, JsonElement el, bool blankSignatures)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.Object:
                w.WriteStartObject();
                foreach (var p in el.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    if (blankSignatures && (p.Name == "manifestHashBlake2b" || p.Name == "manifestSignatureRsa"))
                    {
                        w.WriteString(p.Name, "");
                        continue;
                    }
                    w.WritePropertyName(p.Name);
                    WriteCanonical(w, p.Value, blankSignatures);
                }
                w.WriteEndObject();
                break;
            case JsonValueKind.Array:
                w.WriteStartArray();
                foreach (var i in el.EnumerateArray()) WriteCanonical(w, i, blankSignatures);
                w.WriteEndArray();
                break;
            case JsonValueKind.String: w.WriteStringValue(el.GetString()); break;
            case JsonValueKind.Number: w.WriteRawValue(el.GetRawText());   break;
            case JsonValueKind.True:   w.WriteBooleanValue(true);          break;
            case JsonValueKind.False:  w.WriteBooleanValue(false);         break;
            case JsonValueKind.Null:   w.WriteNullValue();                 break;
        }
    }
}

public static class StackTreeWalker
{
    /// <summary>Walks a glob (rooted at repo) and returns every matching file. Honours allow-list globs.</summary>
    public static IEnumerable<string> Walk(IEnumerable<string> includeGlobs, IEnumerable<string> excludeGlobs)
    {
        var root = StackPaths.RepoRoot;
        var includes = includeGlobs.Select(g => GlobToRegex(g)).ToList();
        var excludes = excludeGlobs.Select(g => GlobToRegex(g)).ToList();
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
            // Ignore obvious build/output noise.
            if (rel.Contains("/bin/") || rel.Contains("/obj/") || rel.Contains("/.git/") ||
                rel.Contains("/node_modules/") || rel.Contains("/.venv/") ||
                rel.Contains("/playwright-report/") || rel.Contains("/test-results/"))
                continue;
            if (!includes.Any(r => r.IsMatch(rel))) continue;
            if (excludes.Any(r => r.IsMatch(rel))) continue;
            yield return file;
        }
    }

    private static System.Text.RegularExpressions.Regex GlobToRegex(string glob)
    {
        var sb = new StringBuilder("^");
        for (int i = 0; i < glob.Length; i++)
        {
            var c = glob[i];
            if (c == '*' && i + 1 < glob.Length && glob[i + 1] == '*')
            {
                sb.Append(".*"); i++;
                if (i + 1 < glob.Length && glob[i + 1] == '/') { sb.Append('/'); i++; }
            }
            else if (c == '*') sb.Append("[^/]*");
            else if (c == '?') sb.Append('.');
            else if (c == '.' || c == '(' || c == ')' || c == '+' || c == '|' || c == '^' || c == '$' || c == '{' || c == '}' || c == '[' || c == ']')
                sb.Append('\\').Append(c);
            else sb.Append(c);
        }
        sb.Append('$');
        return new System.Text.RegularExpressions.Regex(sb.ToString(),
            System.Text.RegularExpressions.RegexOptions.IgnoreCase |
            System.Text.RegularExpressions.RegexOptions.Compiled);
    }
}
