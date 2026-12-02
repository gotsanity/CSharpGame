namespace Game.Core;

/// <summary>One of the eight grid directions. North is toward smaller y.</summary>
public enum Direction
{
    North,
    NorthEast,
    East,
    SouthEast,
    South,
    SouthWest,
    West,
    NorthWest,
}

public static class DirectionExtensions
{
    public static (int Dx, int Dy) Offset(this Direction direction) => direction switch
    {
        Direction.North => (0, -1),
        Direction.NorthEast => (1, -1),
        Direction.East => (1, 0),
        Direction.SouthEast => (1, 1),
        Direction.South => (0, 1),
        Direction.SouthWest => (-1, 1),
        Direction.West => (-1, 0),
        Direction.NorthWest => (-1, -1),
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null),
    };
}
