// Bharat Cinema OS · N11 sub-step N11.1 · BpfTileGrid.
//
// Tile grid constants and helpers. v0 tile size is 16×16
// (deliberately small so test fixtures stay tractable).

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Bpf.V1.Container;

public static class BpfTileGrid
{
    public const int TileWidth  = 16;
    public const int TileHeight = 16;

    public static int ColumnCount(int width)
    {
        if (width <= 0) throw new InvalidOperationException("cinema.bpf.tile|width-non-positive");
        return (width  + TileWidth  - 1) / TileWidth;
    }

    public static int RowCount(int height)
    {
        if (height <= 0) throw new InvalidOperationException("cinema.bpf.tile|height-non-positive");
        return (height + TileHeight - 1) / TileHeight;
    }

    public static bool IsCoveringGrid(IReadOnlyList<ReasonTraceTile> tiles, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        var cols = ColumnCount(width);
        var rows = RowCount(height);
        if (tiles.Count != cols * rows) return false;

        var seen = new HashSet<long>();
        for (var i = 0; i < tiles.Count; i++)
        {
            var t = tiles[i];
            if (t.TileX < 0 || t.TileX >= cols) return false;
            if (t.TileY < 0 || t.TileY >= rows) return false;
            if (!seen.Add(((long)t.TileY << 32) | (uint)t.TileX)) return false;
        }
        return seen.Count == cols * rows;
    }
}
