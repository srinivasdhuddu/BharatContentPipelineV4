using System.Numerics;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Security;

/// <summary>
/// P1.5 — charter / Development binding of <see cref="IKeyProvider"/>.
/// Returns the well-known fixture triple <c>(D=2753, E=17, N=3233)</c>
/// per lock-practice charter rule #9. Reason-trace Ns:
/// <c>cinema.prelaunch.keys</c>.
///
/// <para>This is the ONLY production source file other than
/// <c>SharedLibrary.Receipts.ReceiptKeys</c> that is permitted to hold
/// the literal charter triple values. The
/// <c>ProdFixtureLeakLintTests</c> footprint guard depends on this.</para>
/// </summary>
public sealed class CharterTripleKeyProvider : IKeyProvider
{
    public const string Ns = "cinema.prelaunch.keys";

    private static readonly SignatureKeys Triple =
        new(new BigInteger(2753), new BigInteger(17), new BigInteger(3233));

    public SignatureKeys GetReceiptSigningKeys() => Triple;
}
