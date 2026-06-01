// Bharat Cinema OS · Tier 7.5 · PLE E40 grammar auditor.
// Deterministically audits a NativityLane against PleGrammarRuleCanon
// and emits a signed PleGrammarAuditPacket.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ple.V1;

public static class PleGrammarAuditor
{
    public const string Ns = "cinema.ple.grammar.audit.v1";

    public static PleGrammarAuditPacket Audit(NativityLane lane, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var rules = PleGrammarRuleCanon.Rules(lane);
        if (rules.Count < PleGrammarAuditPacket.MinRuleCount)
            throw new InvalidOperationException(Reason("rule-count-below-min"));

        var draft = new PleGrammarAuditPacket(
            Schema:               PleGrammarAuditPacket.SchemaTag,
            Lane:                 lane,
            LaneOrdinal:          (int)lane,
            LaneTag:              lane.Tag(),
            RuleCount:            rules.Count,
            Rules:                rules,
            PacketHashBlake2bHex: "",
            SignatureHex:         "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            PacketHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PleGrammarAuditPacket p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != PleGrammarAuditPacket.SchemaTag) return false;
        if (p.LaneOrdinal != (int)p.Lane) return false;
        if (!string.Equals(p.LaneTag, p.Lane.Tag(), StringComparison.Ordinal)) return false;
        if (p.Rules is null || p.Rules.Count < PleGrammarAuditPacket.MinRuleCount) return false;
        if (p.RuleCount != p.Rules.Count) return false;
        if (p.PacketHashBlake2bHex?.Length != PleGrammarAuditPacket.HashHexBytes) return false;

        // Re-derive canon and compare ordinals + assertions + evidence.
        var canon = PleGrammarRuleCanon.Rules(p.Lane);
        if (canon.Count != p.Rules.Count) return false;
        for (int i = 0; i < canon.Count; i++)
        {
            if (canon[i].RuleId        != p.Rules[i].RuleId)        return false;
            if (canon[i].RuleOrdinal   != p.Rules[i].RuleOrdinal)   return false;
            if (canon[i].Assertion     != p.Rules[i].Assertion)     return false;
            if (canon[i].EvidenceCount != p.Rules[i].EvidenceCount) return false;
        }

        var draft = p with { PacketHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PacketHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(PleGrammarAuditPacket p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",   p.Schema);
            w.WriteString("lane-tag", p.LaneTag);
            w.WriteNumber("lane-ord", p.LaneOrdinal);
            w.WriteNumber("count",    p.RuleCount);
            w.WriteStartArray("rules");
            foreach (var r in p.Rules)
            {
                w.WriteStartObject();
                w.WriteString("id",       r.RuleId);
                w.WriteNumber("ord",      r.RuleOrdinal);
                w.WriteString("assert",   r.Assertion);
                w.WriteNumber("evidence", r.EvidenceCount);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
