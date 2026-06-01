// Bharat Cinema OS · N8 sub-step N8.1 · BalGeometry.
//
// Signed sealed record describing the cells of the 3-D grid that
// are occluding solids. OccupancyCsv is a canonical CSV of cell
// coords `x,y,z` semicolon-delimited, ordinal-sorted ascending.
//
// Charter Rule 13: only Cell-x/y/z; no pixel/video/frame.

namespace SharedLibrary.Intelligence.Bal.V1.Lattice;

public sealed record BalGeometry(
    string Schema,
    int    Nx,
    int    Ny,
    int    Nz,
    string OccupancyCsv,
    string GeometryHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bal.geometry.v1";
}
