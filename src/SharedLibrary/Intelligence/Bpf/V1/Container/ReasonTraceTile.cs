// Bharat Cinema OS · N11 sub-step N11.2 · ReasonTraceTile.
//
// Per-tile reason-trace carrier. NOT individually signed; carried
// inside the BpfIntermediate bundle and folded into
// ReasonTraceBlockHashBlake2b.

namespace SharedLibrary.Intelligence.Bpf.V1.Container;

public readonly record struct ReasonTraceTile(
    int    TileX,
    int    TileY,
    string ReasonNamespacesCsv);
