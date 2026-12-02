namespace Game.Core;

/// <summary>
/// The simulation seam. A run is created from a seed, takes tick-stamped commands,
/// is advanced N ticks at a time by its caller, and reports back through events and snapshots.
/// </summary>
public sealed class Run
{
    private const int PlayerSpeedFeet = 30;

    private readonly ulong _seed;
    private readonly TileMap _map;
    private readonly Position _playerPosition;
    private long _tick;
    private long _worldTick;

    private Run(ulong seed)
    {
        _seed = seed;
        var random = new GameRandom(seed);
        _map = TileMap.Room(width: random.NextInt(15, 41), height: random.NextInt(8, 21));
        _playerPosition = new Position(random.NextInt(1, _map.Width - 1), random.NextInt(1, _map.Height - 1));
    }

    public static Run Create(ulong seed) => new(seed);

    public void Advance(int ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        for (var i = 0; i < ticks; i++)
        {
            Step();
        }
    }

    public RunSnapshot Snapshot() =>
        new(_seed, _tick, _worldTick, Paused: false, _map, new CreatureSnapshot(_playerPosition, PlayerSpeedFeet));

    private void Step()
    {
        _worldTick++;
        _tick++;
    }
}
