// Bharat Cinema OS · E10.M1 — Matrix 221 cell primitive.
// AXIS-FIX 2026-05-12: story=13 categories, nativity=17 language lanes.

namespace SharedLibrary.Intelligence.Matrix221.V1.Cell;

public sealed record MatrixCell(
    string Schema,
    string StoryAxisTag,
    string NativityAxisTag,
    long SeedMicro,
    string CellHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.matrix.221.cell.v1";
}
