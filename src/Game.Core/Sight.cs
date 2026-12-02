using System.Collections.Immutable;

namespace Game.Core;

/// <summary>How brightly a tile is lit, as the SRD's three levels of light. Ordered from darkest to brightest.</summary>
public enum Light
{
    Dark,
    Dim,
    Bright,
}

/// <summary>
/// What one creature can see right now: for each tile in sight, the light it is seen in. A tile is in sight when
/// it is in line of sight and lit (or within darkvision); the creature's own tile is always in sight, even in
/// darkness. Darkvision is already applied, so a dark tile seen with darkvision reads as <see cref="Light.Dim"/>.
/// </summary>
public sealed class Sight : IEquatable<Sight>
{
    // Per tile: 0 out of sight, otherwise 1 + the Light it is seen in.
    private readonly ImmutableArray<byte> _tiles;

    internal Sight(int width, int height, ImmutableArray<byte> tiles)
    {
        Width = width;
        Height = height;
        _tiles = tiles;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>The light a tile is seen in, or null if it is out of sight.</summary>
    public Light? this[Position position] =>
        Contains(position) && _tiles[position.Y * Width + position.X] is var seen and > 0 ? (Light)(seen - 1) : null;

    public bool CanSee(Position position) => this[position] is not null;

    public bool Equals(Sight? other) =>
        other is not null
        && Width == other.Width
        && Height == other.Height
        && _tiles.AsSpan().SequenceEqual(other._tiles.AsSpan());

    public override bool Equals(object? obj) => Equals(obj as Sight);

    // Deterministic on purpose (ADR-0003).
    public override int GetHashCode() => unchecked((Width * 397) ^ Height);

    private bool Contains(Position position) =>
        position.X >= 0 && position.Y >= 0 && position.X < Width && position.Y < Height;
}

/// <summary>Every tile of the current floor the player has ever seen. Seen tiles stay explored after they leave sight.</summary>
public sealed class ExploredMap : IEquatable<ExploredMap>
{
    private readonly ImmutableArray<bool> _tiles;

    internal ExploredMap(int width, int height, ImmutableArray<bool> tiles)
    {
        Width = width;
        Height = height;
        _tiles = tiles;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Whether the tile has been seen. Positions off the floor are never explored.</summary>
    public bool this[Position position] =>
        position.X >= 0 && position.Y >= 0 && position.X < Width && position.Y < Height
        && _tiles[position.Y * Width + position.X];

    public bool Equals(ExploredMap? other) =>
        other is not null
        && Width == other.Width
        && Height == other.Height
        && _tiles.AsSpan().SequenceEqual(other._tiles.AsSpan());

    public override bool Equals(object? obj) => Equals(obj as ExploredMap);

    // Deterministic on purpose (ADR-0003).
    public override int GetHashCode() => unchecked((Width * 397) ^ Height);
}
