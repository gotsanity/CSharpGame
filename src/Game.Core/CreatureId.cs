namespace Game.Core;

/// <summary>Identifies a creature for the life of a run. Ids are handed out in creation order, starting at 1.</summary>
public readonly record struct CreatureId(int Value) : IComparable<CreatureId>
{
    public int CompareTo(CreatureId other) => Value.CompareTo(other.Value);

    public override string ToString() => $"#{Value}";
}
