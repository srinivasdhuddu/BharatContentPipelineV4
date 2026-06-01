// Bharat Cinema OS — A41 SqlServerConnectionStringBuilder
//
// Pure-static. Constructs the canonical SQL Server connection string from
// a signed contract + an SA password env-key reference. No hand-crafted
// connection strings are permitted anywhere else in the codebase (sibling
// A40 'cloud-tts-primary'-style category enforces). // LAW-6-FALLBACK-OK
//
// Reason-trace Ns = "cinema.stack.sqlserver.connstr".

namespace SharedLibrary.Persistence.SqlServerContract;

using System;

public static class SqlServerConnectionStringBuilder
{
    public const string Ns = "cinema.stack.sqlserver.connstr";

    /// <summary>
    /// Build a connection string from the contract using the SA password env
    /// var as a placeholder token "${ENV_KEY}". Compose / Kubernetes / the
    /// service host substitutes the real value at deploy time.
    /// </summary>
    public static string BuildTemplate(SqlServerContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        return $"Server={contract.ContainerName},{contract.Port};" +
               $"Database={contract.DatabaseName};" +
               $"User Id=sa;" +
               $"Password=${{{contract.SaPasswordEnvKey}}};" +
               $"TrustServerCertificate={(contract.TrustServerCertificate ? "True" : "False")};";
    }

    /// <summary>
    /// Build a connection string with an inlined SA password. Use only at
    /// runtime when the secret is already resolved from a key vault / env.
    /// </summary>
    public static string BuildLive(SqlServerContract contract, string saPassword)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (string.IsNullOrEmpty(saPassword))
            throw new SqlServerContractViolation($"{Ns}.sa-password-empty");
        return $"Server={contract.ContainerName},{contract.Port};" +
               $"Database={contract.DatabaseName};" +
               $"User Id=sa;" +
               $"Password={saPassword};" +
               $"TrustServerCertificate={(contract.TrustServerCertificate ? "True" : "False")};";
    }
}
