using System;
using System.Numerics;
using Microsoft.Extensions.Configuration;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Security;

/// <summary>
/// P1.5 — production binding of <see cref="IKeyProvider"/>. Reads the
/// RSA triple from <see cref="IConfiguration"/> keys
/// <c>RECEIPT_KEYS:D</c>, <c>RECEIPT_KEYS:E</c>, <c>RECEIPT_KEYS:N</c>
/// (which map from env vars <c>RECEIPT_KEYS__D</c>,
/// <c>RECEIPT_KEYS__E</c>, <c>RECEIPT_KEYS__N</c> under the standard
/// .NET environment-variable double-underscore convention).
///
/// <para>
/// Missing or blank values cause <see cref="InvalidOperationException"/>
/// with reason <c>cinema.prelaunch.keys|prod|&lt;key&gt;-required</c>.
/// Mirrors the P1.3 prod-DB composition pattern.
/// </para>
///
/// <para>Reason-trace Ns: <c>cinema.prelaunch.keys</c>.</para>
/// </summary>
public sealed class EnvKeyProvider : IKeyProvider
{
    public const string Ns = "cinema.prelaunch.keys";

    private readonly SignatureKeys _keys;

    public EnvKeyProvider(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var d = ReadRequired(configuration, "D");
        var e = ReadRequired(configuration, "E");
        var n = ReadRequired(configuration, "N");
        _keys = new SignatureKeys(d, e, n);
    }

    public SignatureKeys GetReceiptSigningKeys() => _keys;

    private static BigInteger ReadRequired(IConfiguration cfg, string keyName)
    {
        var raw = cfg["RECEIPT_KEYS:" + keyName];
        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException(Ns + "|prod|" + keyName + "-required");
        if (!BigInteger.TryParse(raw, out var parsed))
            throw new InvalidOperationException(Ns + "|prod|" + keyName + "-not-bigint");
        return parsed;
    }
}
