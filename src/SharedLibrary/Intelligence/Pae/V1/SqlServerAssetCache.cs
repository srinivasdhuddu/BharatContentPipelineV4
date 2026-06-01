// Bharat Cinema OS - ProceduralAssetEngine - SqlServerAssetCache.
//
// Durable IAssetCache backed by the [pae] schema on the existing
// BharatPipelineV3 SQL Server instance (docker-compose service
// `bharat_sqlserver`, see docker-compose.yml). Uses Microsoft.Data
// .SqlClient directly — no EF DbContext — to keep the surface
// pure-static-friendly and free of DI-scope plumbing.
//
// Operates exactly like InMemoryAssetCache (same IAssetCache
// contract, same verify-on-read tamper-eviction, same content-
// addressed Put semantics) but persists across process boundaries
// and across services (Director, Renderer, etc. all share one
// cache).
//
// Reason-trace Ns = "rcos.pae.cache".

namespace SharedLibrary.Intelligence.Pae.V1;

using System;
using System.Data;
using System.Numerics;
using Microsoft.Data.SqlClient;

public sealed class SqlServerAssetCache : IAssetCache
{
    public const string Ns = "rcos.pae.cache";

    private readonly string _connectionString;
    private readonly BigInteger _eExp;
    private readonly BigInteger _n;

    public SqlServerAssetCache(string connectionString, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException(Reason("connection-string-empty"), nameof(connectionString));
        _connectionString = connectionString;
        _eExp = eExp;
        _n = n;
    }

    public EngineEmission? TryGet(string requestHashBlake2b)
    {
        if (string.IsNullOrWhiteSpace(requestHashBlake2b)) return null;

        AssetRequest? request = null;
        AssetManifest? manifest = null;
        string? script = null;

        using (var conn = new SqlConnection(_connectionString))
        {
            conn.Open();

            using (var reqCmd = conn.CreateCommand())
            {
                reqCmd.CommandText = """
                    SELECT TOP (1) JobId, Archetype, Role, NativityCode, StyleHash,
                                   Seed, UtcIso, SignatureHex
                    FROM pae.AssetRequests
                    WHERE RequestHashBlake2b = @h;
                    """;
                reqCmd.Parameters.Add(new SqlParameter("@h", SqlDbType.Char, 64) { Value = requestHashBlake2b });
                using var r = reqCmd.ExecuteReader();
                if (r.Read())
                {
                    request = new AssetRequest(
                        JobId: r.GetString(0),
                        Archetype: (ArchetypeKind)r.GetByte(1),
                        Role: r.GetString(2),
                        NativityCode: r.GetString(3),
                        StyleHash: r.GetString(4),
                        Seed: r.GetInt64(5),
                        UtcIso: r.GetString(6),
                        RequestHashBlake2b: requestHashBlake2b,
                        SignatureHex: r.GetString(7));
                }
            }

            if (request is null) return null;

            using (var manCmd = conn.CreateCommand())
            {
                manCmd.CommandText = """
                    SELECT TOP (1) ManifestHashBlake2b, Archetype, Role, BlendPathHint,
                                   EmittedScriptHashBlake2b, ScriptSchema,
                                   ShapeKeyCatalogSchema, VisemeChannelCount,
                                   EmotionChannelCount, CreatedUtcIso, SignatureHex,
                                   EmittedScript
                    FROM pae.AssetManifests
                    WHERE RequestHashBlake2b = @h
                    ORDER BY CachedAtUtc DESC;
                    """;
                manCmd.Parameters.Add(new SqlParameter("@h", SqlDbType.Char, 64) { Value = requestHashBlake2b });
                using var r = manCmd.ExecuteReader();
                if (r.Read())
                {
                    manifest = new AssetManifest(
                        RequestHashBlake2b: requestHashBlake2b,
                        Archetype: (ArchetypeKind)r.GetByte(1),
                        Role: r.GetString(2),
                        BlendPathHint: r.GetString(3),
                        EmittedScriptHashBlake2b: r.GetString(4),
                        ScriptSchema: r.GetString(5),
                        ShapeKeyCatalogSchema: r.GetString(6),
                        VisemeChannelCount: r.GetInt32(7),
                        EmotionChannelCount: r.GetInt32(8),
                        CreatedUtcIso: r.GetString(9),
                        ManifestHashBlake2b: r.GetString(0),
                        SignatureHex: r.GetString(10));
                    script = r.GetString(11);
                }
            }
        }

        if (manifest is null || script is null) return null;

        if (!AssetRequestSigner.Verify(request, _eExp, _n) ||
            !AssetManifestSigner.Verify(manifest, _eExp, _n))
        {
            EvictByRequestHash(requestHashBlake2b);
            return null;
        }

        return new EngineEmission(script, manifest);
    }

    public void Put(AssetRequest signedRequest, EngineEmission emission)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        ArgumentNullException.ThrowIfNull(emission);

        if (string.IsNullOrWhiteSpace(signedRequest.RequestHashBlake2b))
            throw new InvalidOperationException(Reason("request-hash-empty"));

        if (!string.Equals(emission.Manifest.RequestHashBlake2b,
                           signedRequest.RequestHashBlake2b,
                           StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("manifest-request-hash-mismatch"));

        if (!AssetRequestSigner.Verify(signedRequest, _eExp, _n))
            throw new InvalidOperationException(Reason("request-unverified"));
        if (!AssetManifestSigner.Verify(emission.Manifest, _eExp, _n))
            throw new InvalidOperationException(Reason("manifest-unverified"));

        using var conn = new SqlConnection(_connectionString);
        conn.Open();

        // Content-addressed conflict check (mirrors InMemoryAssetCache).
        using (var existing = conn.CreateCommand())
        {
            existing.CommandText = """
                SELECT TOP (1) m.ManifestHashBlake2b, m.EmittedScript
                FROM pae.AssetManifests m
                WHERE m.RequestHashBlake2b = @h
                ORDER BY m.CachedAtUtc DESC;
                """;
            existing.Parameters.Add(new SqlParameter("@h", SqlDbType.Char, 64) { Value = signedRequest.RequestHashBlake2b });
            using var r = existing.ExecuteReader();
            if (r.Read())
            {
                var priorHash = r.GetString(0);
                var priorScript = r.GetString(1);
                if (!string.Equals(priorHash, emission.Manifest.ManifestHashBlake2b, StringComparison.Ordinal) ||
                    !string.Equals(priorScript, emission.PythonScript, StringComparison.Ordinal))
                    throw new InvalidOperationException(Reason("content-addressed-conflict"));
                return; // identical payload — idempotent no-op
            }
        }

        using var tx = conn.BeginTransaction();

        using (var insReq = conn.CreateCommand())
        {
            insReq.Transaction = tx;
            insReq.CommandText = """
                IF NOT EXISTS (SELECT 1 FROM pae.AssetRequests WHERE RequestHashBlake2b = @h)
                INSERT INTO pae.AssetRequests
                    (RequestHashBlake2b, JobId, Archetype, Role, NativityCode,
                     StyleHash, Seed, UtcIso, SignatureHex)
                VALUES
                    (@h, @jobId, @arch, @role, @nat, @style, @seed, @utc, @sig);
                """;
            insReq.Parameters.Add(new SqlParameter("@h", SqlDbType.Char, 64) { Value = signedRequest.RequestHashBlake2b });
            insReq.Parameters.Add(new SqlParameter("@jobId", SqlDbType.NVarChar, 128) { Value = signedRequest.JobId });
            insReq.Parameters.Add(new SqlParameter("@arch", SqlDbType.TinyInt) { Value = (byte)signedRequest.Archetype });
            insReq.Parameters.Add(new SqlParameter("@role", SqlDbType.NVarChar, 128) { Value = signedRequest.Role });
            insReq.Parameters.Add(new SqlParameter("@nat", SqlDbType.NVarChar, 32) { Value = signedRequest.NativityCode });
            insReq.Parameters.Add(new SqlParameter("@style", SqlDbType.Char, 64) { Value = signedRequest.StyleHash });
            insReq.Parameters.Add(new SqlParameter("@seed", SqlDbType.BigInt) { Value = signedRequest.Seed });
            insReq.Parameters.Add(new SqlParameter("@utc", SqlDbType.Char, 20) { Value = signedRequest.UtcIso });
            insReq.Parameters.Add(new SqlParameter("@sig", SqlDbType.NVarChar, -1) { Value = signedRequest.SignatureHex });
            insReq.ExecuteNonQuery();
        }

        using (var insMan = conn.CreateCommand())
        {
            insMan.Transaction = tx;
            insMan.CommandText = """
                INSERT INTO pae.AssetManifests
                    (ManifestHashBlake2b, RequestHashBlake2b, Archetype, Role,
                     BlendPathHint, EmittedScriptHashBlake2b, ScriptSchema,
                     ShapeKeyCatalogSchema, VisemeChannelCount, EmotionChannelCount,
                     CreatedUtcIso, SignatureHex, EmittedScript)
                VALUES
                    (@mh, @rh, @arch, @role, @blend, @scrHash, @scrSchema,
                     @skSchema, @vis, @emo, @created, @sig, @script);
                """;
            var m = emission.Manifest;
            insMan.Parameters.Add(new SqlParameter("@mh", SqlDbType.Char, 64) { Value = m.ManifestHashBlake2b });
            insMan.Parameters.Add(new SqlParameter("@rh", SqlDbType.Char, 64) { Value = m.RequestHashBlake2b });
            insMan.Parameters.Add(new SqlParameter("@arch", SqlDbType.TinyInt) { Value = (byte)m.Archetype });
            insMan.Parameters.Add(new SqlParameter("@role", SqlDbType.NVarChar, 128) { Value = m.Role });
            insMan.Parameters.Add(new SqlParameter("@blend", SqlDbType.NVarChar, 512) { Value = m.BlendPathHint });
            insMan.Parameters.Add(new SqlParameter("@scrHash", SqlDbType.Char, 64) { Value = m.EmittedScriptHashBlake2b });
            insMan.Parameters.Add(new SqlParameter("@scrSchema", SqlDbType.NVarChar, 128) { Value = m.ScriptSchema });
            insMan.Parameters.Add(new SqlParameter("@skSchema", SqlDbType.NVarChar, 128) { Value = m.ShapeKeyCatalogSchema });
            insMan.Parameters.Add(new SqlParameter("@vis", SqlDbType.Int) { Value = m.VisemeChannelCount });
            insMan.Parameters.Add(new SqlParameter("@emo", SqlDbType.Int) { Value = m.EmotionChannelCount });
            insMan.Parameters.Add(new SqlParameter("@created", SqlDbType.Char, 20) { Value = m.CreatedUtcIso });
            insMan.Parameters.Add(new SqlParameter("@sig", SqlDbType.NVarChar, -1) { Value = m.SignatureHex });
            insMan.Parameters.Add(new SqlParameter("@script", SqlDbType.NVarChar, -1) { Value = emission.PythonScript });
            insMan.ExecuteNonQuery();
        }

        tx.Commit();
    }

    private void EvictByRequestHash(string requestHashBlake2b)
    {
        using var conn = new SqlConnection(_connectionString);
        conn.Open();
        using var tx = conn.BeginTransaction();

        using (var d1 = conn.CreateCommand())
        {
            d1.Transaction = tx;
            d1.CommandText = "DELETE FROM pae.AssetManifests WHERE RequestHashBlake2b = @h;";
            d1.Parameters.Add(new SqlParameter("@h", SqlDbType.Char, 64) { Value = requestHashBlake2b });
            d1.ExecuteNonQuery();
        }
        using (var d2 = conn.CreateCommand())
        {
            d2.Transaction = tx;
            d2.CommandText = "DELETE FROM pae.AssetRequests WHERE RequestHashBlake2b = @h;";
            d2.Parameters.Add(new SqlParameter("@h", SqlDbType.Char, 64) { Value = requestHashBlake2b });
            d2.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
