namespace Game.Core;

/// <summary>
/// Something a creature does with its bonus action, which has its own 6-second cooldown independent of the action
/// (ADR-0001). Rejected with an <see cref="ActionRejected"/> event, changing nothing, if the bonus action is still on
/// cooldown or the world is paused; otherwise it emits <see cref="BonusActionUsed"/> and then does what it does.
/// </summary>
/// <remarks>Each bonus action is a subclass (Cunning Action, and later others) that says only what it does.</remarks>
public abstract record BonusActionCommand(long Tick, CreatureId Creature) : CreatureCommand(Tick, Creature)
{
    /// <summary>What the bonus action is called in events, e.g. "Cunning Action (Dash)".</summary>
    internal abstract string BonusActionName { get; }

    internal sealed override void ApplyTo(World world, Creature creature)
    {
        if (world.TryUseBonusAction(creature, BonusActionName, Tick))
        {
            Perform(world, creature);
        }
    }

    /// <summary>What the bonus action does, once its cooldown has been paid. Must not throw.</summary>
    internal abstract void Perform(World world, Creature creature);
}

/// <summary>The three options of the Rogue's Cunning Action (SRD 5.2.1).</summary>
public enum CunningAction
{
    Dash,
    Disengage,
    Hide,
}

/// <summary>
/// Cunning Action: Dash, Disengage or Hide as a bonus action. Its rules have not been built yet (Rogue, #27; Hide,
/// #21), so for now it only uses the bonus action: the simulation accepts, records and times it, and it changes
/// nothing else until those slices land. Only the player may use it; #27 limits it further, to Rogues.
/// </summary>
public sealed record CunningActionCommand(long Tick, CreatureId Creature, CunningAction Option) : BonusActionCommand(Tick, Creature)
{
    internal override string BonusActionName => $"Cunning Action ({Option})";

    internal override void Validate(World world)
    {
        if (!Enum.IsDefined(Option))
        {
            throw new ArgumentOutOfRangeException("command", Option, "Not a Cunning Action option.");
        }

        // Until the Rogue (#27) limits it to Rogues, only the player has it.
        if (!world.IsPlayer(Creature))
        {
            throw new ArgumentException($"Only the player can use Cunning Action, not {Creature}.", "command");
        }

        base.Validate(world);
    }

    internal override void Perform(World world, Creature creature)
    {
    }
}
