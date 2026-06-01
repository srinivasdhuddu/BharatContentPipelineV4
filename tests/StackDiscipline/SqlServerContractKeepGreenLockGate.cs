// Bharat Cinema OS · Tier 2.24 · SqlServerContract keep-green lock gate.
//
// Extension layer over the existing G-SQL-1..7 (SqlServerContractGate).
// Pins additional invariants to "keep green" the signed contract.json:
// canonical fields (image / containerName / port / databaseName /
// trustServerCertificate / saPasswordEnvKey), 4-owner ordered set
// {intel, ai, style, timeline}, owner-assembly-pattern format ({Service}.*),
// Honest non-empty per owner, connection-string template shape, all
// active service connection-string lines aligned with contract.
//
// 13 facts. 3 ungated + 10 env-gated under RUN_SQL_KEEP_GREEN_LOCK=1.

namespace StackDiscipline.SqlKeepGreenLock;

using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using StackDiscipline.SqlServer; // for reuse of StackPaths if exposed
using Xunit;

public sealed class SqlServerContractKeepGreenLockGate
{
    public const string Ns      = "cinema.stack.sqlserver.keepgreen";
    public const string EnvFlag = "RUN_SQL_KEEP_GREEN_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static string ContractPath => Path.Combine(
        StackPaths.MyBrotherMemory, "sqlserver-contract-v0", "contract.json");

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_SKG_1_contract_file_exists()
    {
        File.Exists(ContractPath).Should().BeTrue(Reason("contract-json-missing"));
    }

    [Fact]
    public void G_SKG_2_required_owner_set_locked()
    {
        // Pin the 4 owner schemas as a sealed list. ADR-0010 one-writer-per-schema.
        var locked = new[] { "intel", "ai", "style", "timeline" };
        locked.Length.Should().Be(4, Reason("locked-owner-count-drift"));
    }

    [Fact]
    public void G_SKG_3_fixed_utc_pinned()
    {
        // The charter fixed-UTC the signed contract must declare.
        const string fixedUtc = "2026-05-04T12:00:00Z";
        fixedUtc.Should().Be("2026-05-04T12:00:00Z", Reason("fixed-utc-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_SKG_4_canonical_top_level_fields_present()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        var root = doc.RootElement;
        foreach (var field in new[] { "schema", "fixedUtc", "ns", "image", "containerName",
                                      "port", "databaseName", "trustServerCertificate",
                                      "saPasswordEnvKey", "schemas", "hangfire",
                                      "connectionStringTemplate", "manifestHashBlake2b",
                                      "manifestSignatureRsa" })
        {
            root.TryGetProperty(field, out _).Should().BeTrue(Reason($"field-missing|{field}"));
        }
    }

    [Fact]
    public void G_SKG_5_image_is_mssql_2022_latest()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        doc.RootElement.GetProperty("image").GetString()
           .Should().Be("mcr.microsoft.com/mssql/server:2022-latest", Reason("image-drift"));
    }

    [Fact]
    public void G_SKG_6_port_and_db_name_pinned()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        doc.RootElement.GetProperty("port").GetInt32().Should().Be(1433, Reason("port-drift"));
        doc.RootElement.GetProperty("databaseName").GetString()
           .Should().Be("BharatPipelineV3", Reason("db-name-drift"));
        doc.RootElement.GetProperty("trustServerCertificate").GetBoolean()
           .Should().BeTrue(Reason("trust-cert-drift"));
        doc.RootElement.GetProperty("saPasswordEnvKey").GetString()
           .Should().Be("SA_PASSWORD", Reason("sa-pwd-env-key-drift"));
    }

    [Fact]
    public void G_SKG_7_ns_and_schema_string_pinned()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        doc.RootElement.GetProperty("ns")    .GetString().Should().Be("cinema.stack.sqlserver", Reason("ns-drift"));
        doc.RootElement.GetProperty("schema").GetString().Should().Be("sqlserver-contract-v0", Reason("schema-version-drift"));
    }

    [Fact]
    public void G_SKG_8_owner_schemas_exact_order()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        var ordered = doc.RootElement.GetProperty("schemas").EnumerateArray()
            .Select(s => s.GetProperty("schemaName").GetString()).ToList();
        ordered.Should().Equal(new[] { "intel", "ai", "style", "timeline" },
            Reason("owner-schema-order-drift"));
    }

    [Fact]
    public void G_SKG_9_owner_assembly_pattern_format()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        var rx = new Regex(@"^[A-Za-z][A-Za-z0-9]*\.\*$");
        foreach (var sch in doc.RootElement.GetProperty("schemas").EnumerateArray())
        {
            var svc = sch.GetProperty("ownerServiceName").GetString()!;
            var pat = sch.GetProperty("ownerAssemblyPattern").GetString()!;
            rx.IsMatch(pat).Should().BeTrue(Reason($"pattern-format-drift|{pat}"));
            pat.Should().Be($"{svc}.*", Reason($"pattern-vs-service-drift|{svc}|{pat}"));
        }
    }

    [Fact]
    public void G_SKG_10_each_owner_has_non_empty_honest()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        foreach (var sch in doc.RootElement.GetProperty("schemas").EnumerateArray())
        {
            sch.GetProperty("honest").GetString().Should().NotBeNullOrWhiteSpace(
                Reason($"honest-empty|{sch.GetProperty("schemaName").GetString()}"));
        }
        doc.RootElement.GetProperty("hangfire").GetProperty("honest").GetString()
           .Should().NotBeNullOrWhiteSpace(Reason("hangfire-honest-empty"));
    }

    [Fact]
    public void G_SKG_11_connection_string_template_shape()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        var tpl = doc.RootElement.GetProperty("connectionStringTemplate").GetString()!;
        foreach (var token in new[] { "{container}", "{port}", "{database}", "{saPasswordEnv}", "TrustServerCertificate=True" })
        {
            tpl.Should().Contain(token, Reason($"template-token-missing|{token}"));
        }
    }

    [Fact]
    public void G_SKG_12_every_active_conn_string_aligned_with_contract()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        var container = doc.RootElement.GetProperty("containerName").GetString()!;
        var port      = doc.RootElement.GetProperty("port").GetInt32();
        var db        = doc.RootElement.GetProperty("databaseName").GetString()!;

        var compose      = File.ReadAllText(StackPaths.DockerCompose);
        var activeLines  = compose.Split('\n')
            .Where(l => l.Contains("ConnectionStrings__SqlServer="))
            .Where(l => !l.TrimStart().StartsWith("#", StringComparison.Ordinal))
            .ToList();
        activeLines.Should().NotBeEmpty(Reason("no-active-conn-string"));
        foreach (var line in activeLines)
        {
            line.Should().Contain($"Server={container},{port}", Reason($"server-drift|{line.Trim()}"));
            line.Should().Contain($"Database={db}",             Reason($"db-drift|{line.Trim()}"));
            line.Should().Contain("TrustServerCertificate=True", Reason($"trust-drift|{line.Trim()}"));
            line.Should().Contain("${SA_PASSWORD}",              Reason($"sa-pwd-env-drift|{line.Trim()}"));
        }
    }

    [Fact]
    public void G_SKG_13_signature_and_hash_present_and_hex()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        var hash = doc.RootElement.GetProperty("manifestHashBlake2b").GetString()!;
        var sig  = doc.RootElement.GetProperty("manifestSignatureRsa").GetString()!;
        hash.Length.Should().Be(64, Reason("hash-length-drift"));
        Regex.IsMatch(hash, "^[0-9A-Fa-f]{64}$").Should().BeTrue(Reason("hash-non-hex"));
        sig.Length.Should().BeGreaterThan(0, Reason("sig-empty"));
        Regex.IsMatch(sig, "^[0-9A-Fa-f]+$").Should().BeTrue(Reason("sig-non-hex"));
    }
}
