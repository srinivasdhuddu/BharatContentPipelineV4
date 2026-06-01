// Bharat Cinema OS — A41 SchemaOwnerGuard
//
// Pure-static enforcement of ADR-0010 one-writer-per-schema. Given a set of
// pending entity entries (schema + caller assembly), refuses any cross-
// schema write with a Law-18 reason string.
//
// Wired into each service's DbContext.SaveChanges/SaveChangesAsync override.
// Wiring is brother-triggered, not auto-injected.
//
// Reason-trace Ns = "cinema.stack.sqlserver.owner".

namespace SharedLibrary.Persistence.SqlServerContract;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

public static class SchemaOwnerGuard
{
    public const string Ns = "cinema.stack.sqlserver.owner";
    public const string DefaultSchema = "dbo";

    public readonly record struct PendingWrite(string SchemaName, string CallerAssembly);

    /// <summary>
    /// Validates each pending write against the contract. Throws on the first
    /// violation with a reason naming the caller assembly + schema + ADR.
    /// Pure-static; no I/O.
    /// </summary>
    public static void EnforceOrThrow(
        SqlServerContract contract,
        IEnumerable<PendingWrite> writes)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(writes);

        foreach (var w in writes)
        {
            // 'dbo' and 'hangfire' have explicit owners; everything else must
            // appear in the contract.
            if (w.SchemaName == DefaultSchema) continue;

            if (w.SchemaName == contract.Hangfire.StorageSchema)
            {
                if (!Regex.IsMatch(w.CallerAssembly, contract.Hangfire.OwnerAssemblyPattern))
                    throw new SqlServerContractViolation(
                        $"{Ns}.cross-schema-write|caller={w.CallerAssembly}|" +
                        $"schema={w.SchemaName}|owner={contract.Hangfire.OwnerServiceName}|ADR-0010");
                continue;
            }

            var owner = contract.Schemas.FirstOrDefault(s => s.SchemaName == w.SchemaName);
            if (owner is null)
                throw new SqlServerContractViolation(
                    $"{Ns}.unknown-schema|schema={w.SchemaName}|caller={w.CallerAssembly}");

            if (!Regex.IsMatch(w.CallerAssembly, owner.OwnerAssemblyPattern))
                throw new SqlServerContractViolation(
                    $"{Ns}.cross-schema-write|caller={w.CallerAssembly}|" +
                    $"schema={w.SchemaName}|owner={owner.OwnerServiceName}|ADR-0010");
        }
    }
}
