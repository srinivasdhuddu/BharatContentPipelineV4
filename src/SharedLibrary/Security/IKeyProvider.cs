using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Security;

/// <summary>
/// P1.5 — prod boundary for the RSA triple used to sign receipts.
/// Reason-trace Ns: <c>cinema.prelaunch.keys</c>.
///
/// <para>
/// Replaces the previous pattern of reaching into the charter-fixture
/// constants <c>ReceiptKeys.D / .E / .N / .Fixture</c> directly from
/// prod controllers and services. The kernel signer
/// <c>RsaModularSign.Sign(msg, d, n)</c> stays pure — only key sourcing
/// moves behind this interface.
/// </para>
///
/// <para>
/// Two registered implementations:
/// </para>
/// <list type="bullet">
///   <item><see cref="CharterTripleKeyProvider"/> — Development /
///   test binding. Returns the charter triple
///   <c>(D=2753, E=17, N=3233)</c> verbatim.</item>
///   <item><see cref="EnvKeyProvider"/> — non-Development binding.
///   Reads <c>RECEIPT_KEYS:D</c>, <c>RECEIPT_KEYS:E</c>,
///   <c>RECEIPT_KEYS:N</c> from <see cref="IConfiguration"/> as decimal
///   <see cref="System.Numerics.BigInteger"/> strings. Missing values
///   under non-Development throw <see cref="System.InvalidOperationException"/>
///   with reason <c>cinema.prelaunch.keys|prod|&lt;key&gt;-required</c>.</item>
/// </list>
/// </summary>
public interface IKeyProvider
{
    /// <summary>The RSA triple used to sign receipts in the current
    /// environment.</summary>
    SignatureKeys GetReceiptSigningKeys();
}
