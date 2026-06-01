// Bharat Cinema OS · E10.M4 — Matrix runner.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.Matrix221.V1.Bundle;
using SharedLibrary.Intelligence.Matrix221.V1.Cell;
using SharedLibrary.Intelligence.Matrix221.V1.Receipt;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Matrix221.V1.Runner;

public static class MatrixRunner
{
    public const string Ns = "cinema.matrix.221.runner";

    public static ImmutableArray<MatrixCellReceipt> RunAll(MatrixSeedBundle bundle, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        if (!MatrixSeedBundleSigner.Verify(bundle, eExp, n))
            throw new InvalidOperationException(Reason("bundle-unsigned"));

        var cells = MatrixSeedBundleExpander.Expand(bundle, d, eExp, n);
        var receipts = ImmutableArray.CreateBuilder<MatrixCellReceipt>(cells.Length);
        foreach (var cell in cells)
        {
            var bytes = FixtureOutputBytes(bundle.MasterSeedMicro, cell.StoryAxisTag, cell.NativityAxisTag);
            var receipt = MatrixCellReceiptSigner.Assemble(cell, bytes, selfCertPass: true, d, eExp, n);
            receipts.Add(receipt);
        }
        return receipts.ToImmutable();
    }

    public static byte[] FixtureOutputBytes(long masterSeed, string story, string nativity)
    {
        var payload = Encoding.UTF8.GetBytes(
            string.Format(CultureInfo.InvariantCulture, "matrix.221.fixture:{0}:{1}:{2}", masterSeed, story, nativity));
        return Blake2bHash.Hash(payload, 32).Digest;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
