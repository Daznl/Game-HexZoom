using System;
using System.Collections;
using System.Collections.Generic;

// Something kept for every tile of a grid (the map's blocks, the buildings drawn on it, the roads
// leaving each tile), stored by the grid's tile number, so nothing assumes a width x height map.
public sealed class TileLayer<T> : IEnumerable<T>
{
    public IGrid Grid { get; }
    private readonly T[] tiles;

    public TileLayer(IGrid grid)
    {
        Grid = grid ?? throw new ArgumentNullException(nameof(grid));
        tiles = new T[grid.Count];
    }

    public T this[int x, int y]
    {
        get => tiles[Grid.Index(x, y)];
        set => tiles[Grid.Index(x, y)] = value;
    }

    // The value at (x, y), or the default when there is no such place.
    public T At(int x, int y) => Grid.Contains(x, y) ? tiles[Grid.Index(x, y)] : default;

    public T this[int index]
    {
        get => tiles[index];
        set => tiles[index] = value;
    }

    public int Count => tiles.Length;

    // Every tile's value, in tile number order.
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)tiles).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => tiles.GetEnumerator();
}
