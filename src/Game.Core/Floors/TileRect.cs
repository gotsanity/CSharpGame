namespace Game.Core;

/// <summary>A rectangle of tiles: <see cref="X"/> and <see cref="Y"/> inclusive, <see cref="Right"/> and <see cref="Bottom"/> exclusive.</summary>
public readonly record struct TileRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool Contains(Position position) =>
        position.X >= X && position.Y >= Y && position.X < Right && position.Y < Bottom;

    public override string ToString() => $"[{X}, {Y} {Width}x{Height}]";
}
