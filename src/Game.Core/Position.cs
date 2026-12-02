namespace Game.Core;

/// <summary>A tile coordinate. Each tile is a 5-ft square; x grows east, y grows south.</summary>
public readonly record struct Position(int X, int Y)
{
    public Position Step(Direction direction)
    {
        var (dx, dy) = direction.Offset();
        return new Position(X + dx, Y + dy);
    }

    public override string ToString() => $"({X}, {Y})";
}
