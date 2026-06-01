// Bharat Cinema OS · PilotFence substrate · PF-7 (scanner).
//
// Pure-static registry-driven scanner. Reads assembly metadata via
// System.Reflection.Metadata (no runtime load) and returns FQNs whose
// (namespace, simple-type-name) match ANY rule in the supplied signed
// PilotFenceManifest.
//
// Pilot-AGNOSTIC: zero literal pilot product names (the original
// pilot product / SecondMovie / FilmN are just signed inventory rows)
// product name appears in this file. The match function is fed by
// PilotFenceRule rows from the signed manifest.
//
// Reason-trace Ns = "cinema.pf.scanner".

namespace SharedLibrary.Intelligence.Director.V1.PilotFence;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

public static class PilotFenceScanner
{
    public const string Ns = "cinema.pf.scanner";

    public static string Reason(string detail) => $"{Ns}|{detail}";

    public static ImmutableArray<string> Scan(string assemblyPath, PilotFenceManifest manifest)
    {
        if (string.IsNullOrWhiteSpace(assemblyPath))
            throw new ArgumentException(Reason("assembly-path-empty"), nameof(assemblyPath));
        if (!File.Exists(assemblyPath))
            throw new FileNotFoundException(Reason("assembly-not-found"), assemblyPath);
        ArgumentNullException.ThrowIfNull(manifest);
        PilotFenceManifestSigner.ValidateInvariants(manifest);

        using var fs = File.OpenRead(assemblyPath);
        using var pe = new PEReader(fs);
        if (!pe.HasMetadata) return ImmutableArray<string>.Empty;

        var reader  = pe.GetMetadataReader();
        var matches = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var h in reader.TypeReferences)
        {
            var tr   = reader.GetTypeReference(h);
            var name = reader.GetString(tr.Name);
            var ns   = reader.GetString(tr.Namespace);
            var fqn  = string.IsNullOrEmpty(ns) ? name : ns + "." + name;

            foreach (var rule in manifest.Rules)
                if (RuleMatches(rule, ns, name)) { matches.Add(fqn); break; }
        }

        return matches.ToImmutableArray();
    }

    /// <summary>
    /// Public match function — generic. Returns true iff the supplied
    /// (namespace, simple-type-name) is fenced under the given rule.
    /// Exclusions (e.g. the rule's own management types) win first.
    /// </summary>
    public static bool RuleMatches(PilotFenceRule rule, string? @namespace, string? typeSimpleName)
    {
        ArgumentNullException.ThrowIfNull(rule);

        // Type-name exclusions first — these are fence-management types
        // that share the prefix but must NOT be counted as offenders.
        if (!string.IsNullOrEmpty(typeSimpleName))
        {
            foreach (var ex in rule.TypeNamePrefixExclusions)
                if (typeSimpleName!.StartsWith(ex, StringComparison.Ordinal))
                    return false;
        }

        // Namespace prefix match.
        if (!string.IsNullOrEmpty(@namespace) && !string.IsNullOrEmpty(rule.NamespacePrefix))
        {
            var prefix = rule.NamespacePrefix;
            // Match: namespace == prefix, namespace.StartsWith(prefix + "."),
            // namespace.Contains("." + prefix + "."), namespace.EndsWith("." + prefix).
            if (@namespace.Equals(prefix, StringComparison.Ordinal)) return true;
            if (@namespace.StartsWith(prefix + ".", StringComparison.Ordinal)) return true;
            if (@namespace.Contains("." + prefix + ".", StringComparison.Ordinal)) return true;
            if (@namespace.EndsWith("." + prefix, StringComparison.Ordinal)) return true;
        }

        if (!string.IsNullOrEmpty(typeSimpleName))
        {
            foreach (var p in rule.TypeNamePrefixes)
                if (typeSimpleName!.StartsWith(p, StringComparison.Ordinal)) return true;
            foreach (var e in rule.TypeNameExactMatches)
                if (typeSimpleName!.Equals(e, StringComparison.Ordinal)) return true;
        }

        return false;
    }
}
