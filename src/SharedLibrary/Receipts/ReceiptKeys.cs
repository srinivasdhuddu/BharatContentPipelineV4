using System;
using System.Numerics;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Receipts;

/// <summary>
/// RCOS-L1 — Charter receipt keys (Ns <c>cinema.rcos.receipts.keys</c>).
/// Fixture-mode RSA triple per the lock charter rule #9: D=2753, E=17, N=3233.
/// <para>
/// <b>P1.5 (2026-05-13):</b> production code MUST consume keys through
/// <see cref="SharedLibrary.Security.IKeyProvider"/> instead of these
/// statics. The lint suite <c>IKeyProviderLintTests</c> enforces that
/// <c>ReceiptKeys.D / .E / .N / .Fixture</c> has zero call sites under
/// <c>src/</c> outside this file and the
/// <c>SharedLibrary.Security.CharterTripleKeyProvider</c>. Tests may
/// still use the constants directly.
/// </para>
/// </summary>
[Obsolete("Test-only. Production code must inject IKeyProvider (P1.5).", error: false)]
public static class ReceiptKeys
{
    public static readonly BigInteger D = 2753;
    public static readonly BigInteger E = 17;
    public static readonly BigInteger N = 3233;

    public static SignatureKeys Fixture { get; } = new(D, E, N);
}
