// Bharat Cinema OS — A41 SqlServerContractGate
//
// Falsifying gates G-SQL-1..7 over the signed contract.json + the running
// docker-compose.yml + every service's connection-string posture.
// Reason-trace Ns = "cinema.stack.sqlserver".
//
// The runtime SchemaOwnerGuard middleware ships in
// SharedLibrary/Persistence/SqlServerContract/ and is wired into each
// DbContext at startup (locked by brother's trigger; not auto-wired here).

namespace StackDiscipline.SqlServer;

using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

public sealed class SqlServerContractGate
{
    public const string Ns = "cinema.stack.sqlserver";
    public const string EnvFlag = "RUN_SQLSERVER_CONTRACT_LOCK";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static string ContractPath => Path.Combine(
        StackPaths.MyBrotherMemory, "sqlserver-contract-v0", "contract.json");

    [Fact(DisplayName = "G-SQL-1 contract present, 4 owner schemas + hangfire")]
    public void G_SQL_1_ContractShape()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        var schemas = doc.RootElement.GetProperty("schemas").EnumerateArray()
            .Select(s => s.GetProperty("schemaName").GetString())
            .ToList();
        schemas.Should().Contain(new[] { "intel", "ai", "style", "timeline" },
            $"{Ns} four ADR-0010 owner schemas required");
        doc.RootElement.GetProperty("hangfire").GetProperty("storageSchema").GetString()
            .Should().Be("hangfire", $"{Ns} Hangfire storage schema must be 'hangfire'");
    }

    [Fact(DisplayName = "G-SQL-2 unsigned contract => freeze refusal")]
    public void G_SQL_2_FrozenOnUnsigned()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        var (signed, _, _) = StackCanonReader.ReadSignature(doc);
        if (!signed)
            throw new InvalidOperationException($"{Ns}.frozen.no-contract (signer tool has not run yet)");
    }

    [Fact(DisplayName = "G-SQL-3 connection strings in docker-compose match container,port")]
    public void G_SQL_3_ConnectionStringFormat()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        var container = doc.RootElement.GetProperty("containerName").GetString();
        var port      = doc.RootElement.GetProperty("port").GetInt32();
        var expected  = $"Server={container},{port}";

        var compose = File.ReadAllText(StackPaths.DockerCompose);
        var connLines = compose.Split('\n').Where(l => l.Contains("ConnectionStrings__SqlServer=")).ToList();
        connLines.Should().NotBeEmpty($"{Ns}.no-sqlserver-connection-string");
        foreach (var line in connLines)
        {
            line.Should().Contain(expected, $"{Ns}.connection-string-drift|line={line.Trim()}");
            line.Should().Contain("TrustServerCertificate=True",
                $"{Ns}.trust-cert-missing|line={line.Trim()}");
        }
    }

    [Fact(DisplayName = "G-SQL-4 docker-compose image / container / port match contract")]
    public void G_SQL_4_ComposeAlignment()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        var image     = doc.RootElement.GetProperty("image").GetString()!;
        var container = doc.RootElement.GetProperty("containerName").GetString()!;
        var port      = doc.RootElement.GetProperty("port").GetInt32();

        var compose = File.ReadAllText(StackPaths.DockerCompose);
        compose.Should().Contain($"image: {image}",     $"{Ns}.compose-image-drift");
        compose.Should().Contain($"container_name: {container}", $"{Ns}.compose-container-drift");
        compose.Should().Contain($"\"{port}:{port}\"", $"{Ns}.compose-port-drift");
    }

    [Fact(DisplayName = "G-SQL-5 SchemaOwner ADR-0010 references present in contract")]
    public void G_SQL_5_AdrReference()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        foreach (var sch in doc.RootElement.GetProperty("schemas").EnumerateArray())
        {
            sch.GetProperty("adrReference").GetString().Should().Be("ADR-0010",
                $"{Ns}.adr-reference-drift|schema={sch.GetProperty("schemaName").GetString()}");
        }
    }

    [Fact(DisplayName = "G-SQL-6 Hangfire contract: retention 30d, dashboard auth, daily backup")]
    public void G_SQL_6_HangfireDurability()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        var hf = doc.RootElement.GetProperty("hangfire");
        hf.GetProperty("jobRetentionDays").GetInt32().Should().Be(30, $"{Ns}.hangfire-retention-drift");
        hf.GetProperty("dashboardAuthRequired").GetBoolean().Should().BeTrue($"{Ns}.hangfire-dashboard-auth-drift");
        hf.GetProperty("backupCadence").GetString().Should().Be("daily", $"{Ns}.hangfire-backup-drift");
    }

    [Fact(DisplayName = "G-SQL-7 tamper detection (Blake2b recompute vs declared)")]
    public void G_SQL_7_TamperRefusal()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ContractPath);
        var (signed, declared, _) = StackCanonReader.ReadSignature(doc);
        if (!signed) return;
        var recomputed = StackCanonReader.ComputeCanonHash(ContractPath);
        recomputed.Should().Be(declared, $"{Ns}.tamper-refusal");
    }
}
