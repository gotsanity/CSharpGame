using System.Globalization;
using Game.Core;

namespace Game.Tui.Prose;

/// <summary>How a log line is colored: by whether it is damage dealt, damage taken, a change of state, or neither.</summary>
public enum LogTone
{
    Neutral,
    DamageDealt,
    DamageTaken,
    Status,
}

/// <summary>One line of the combat log: the prose, and the roll that decided it, shown dimmed after it.</summary>
/// <param name="Detail">The dice in brief, e.g. "(14 vs 16)"; null when there is none.</param>
public sealed record LogLine(string Text, string? Detail, LogTone Tone);

/// <summary>
/// Writes the combat log from events: prose such as "The goblin warrior's scimitar misses you." with the roll
/// after it, e.g. "(14 vs 18)". Pure, so it can be tested without a terminal.
/// </summary>
public static class CombatProse
{
    /// <summary>The log line for an event, or null if it is not worth telling; names come from the snapshot.</summary>
    public static LogLine? For(GameEvent gameEvent, RunSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(gameEvent);
        ArgumentNullException.ThrowIfNull(snapshot);
        return gameEvent switch
        {
            AttackResolved attack => Attack(attack, snapshot),
            CreatureDied died when died.Creature == snapshot.PlayerId => new LogLine("You die.", null, LogTone.DamageTaken),
            CreatureDied died => new LogLine($"{Capitalized(Name(died.Creature, snapshot))} dies.", null, LogTone.Status),
            CreatureNoticed noticed when noticed.Noticed == snapshot.PlayerId =>
                new LogLine($"{Capitalized(Name(noticed.Creature, snapshot))} notices you!", null, LogTone.Status),
            ActionRejected rejected when rejected.Creature == snapshot.PlayerId => Rejected(rejected, snapshot),
            CombatStarted => new LogLine("Combat begins!", null, LogTone.Status),
            CombatEnded => new LogLine("Combat is over.", null, LogTone.Status),
            InitiativeRolled rolled => Initiative(rolled, snapshot),
            _ when MessageText.For(gameEvent, snapshot) is { } text => new LogLine(text, null, LogTone.Neutral),
            _ => null,
        };
    }

    /// <summary>What the death screen says: who killed the player, where and when, and the run's seed.</summary>
    public static string DeathSummary(RunSnapshot snapshot, RunEnded ended)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(ended);
        var seconds = snapshot.WorldTick / Run.TicksPerSecond;
        var time = string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
        return $"You were killed by {Name(ended.Killer, snapshot)} on floor {snapshot.FloorNumber}, {time} into the run.\n\nSeed {snapshot.Seed}";
    }

    /// <summary>
    /// The action cooldown as a bar of <paramref name="width"/> cells that fills as the action comes ready: empty
    /// just after acting, full when ready.
    /// </summary>
    public static string CooldownBar(int ticksLeft, int width)
    {
        var left = Math.Clamp(ticksLeft, 0, Run.TicksPerRound);
        var filled = (Run.TicksPerRound - left) * width / Run.TicksPerRound;
        return new string('█', filled) + new string('░', width - filled);
    }

    private static LogLine Attack(AttackResolved attack, RunSnapshot snapshot)
    {
        var byPlayer = attack.Attacker == snapshot.PlayerId;
        var onPlayer = attack.Target == snapshot.PlayerId;
        var attacker = byPlayer ? "you" : Name(attack.Attacker, snapshot);
        var target = onPlayer ? "you" : Name(attack.Target, snapshot);
        var weapon = attack.Attack.ToLowerInvariant();
        var their = byPlayer ? "your" : "its";
        var detail = attack.Roll.D20 switch
        {
            20 => "(natural 20)",
            1 => "(natural 1)",
            _ => string.Create(CultureInfo.InvariantCulture, $"({attack.Roll.Total} vs {attack.ArmorClass})"),
        };
        var tone = !attack.Hit ? LogTone.Neutral : onPlayer ? LogTone.DamageTaken : byPlayer ? LogTone.DamageDealt : LogTone.Neutral;

        if (attack.Damage is not { } damage)
        {
            var whose = byPlayer ? "your" : $"{attacker}'s";
            return new LogLine(Capitalized($"{whose} {weapon} misses {target}."), detail, tone);
        }

        var amount = $"{damage.Total} {damage.Type.ToString().ToLowerInvariant()} damage";
        var text = attack.Outcome == AttackOutcome.CriticalHit
            ? $"{attacker} {Verb(byPlayer, "land", "lands")} a critical hit on {target} with {their} {weapon} for {amount}!"
            : $"{attacker} {Verb(byPlayer, "hit", "hits")} {target} with {their} {weapon} for {amount}.";
        return new LogLine(Capitalized(text), detail, tone);
    }

    private static LogLine Rejected(ActionRejected rejected, RunSnapshot snapshot) => rejected.Reason switch
    {
        ActionRejection.OnCooldown => new LogLine(
            "You are not ready to act again yet.",
            string.Create(CultureInfo.InvariantCulture, $"({rejected.CooldownTicksLeft / (double)Run.TicksPerSecond:0.0} s)"),
            LogTone.Neutral),
        ActionRejection.NoTarget => new LogLine("There is nothing in sight to attack.", null, LogTone.Neutral),
        ActionRejection.NoAttack => new LogLine("You have no way to attack.", null, LogTone.Neutral),
        ActionRejection.OutOfReach => new LogLine(
            snapshot.Target is { } target ? $"{Capitalized(Name(target.Id, snapshot))} is out of reach." : "Your target is out of reach.",
            null,
            LogTone.Neutral),
        ActionRejection.BonusActionOnCooldown => new LogLine(
            "Your bonus action is not ready yet.",
            string.Create(CultureInfo.InvariantCulture, $"({rejected.CooldownTicksLeft / (double)Run.TicksPerSecond:0.0} s)"),
            LogTone.Neutral),
        _ => new LogLine("The world is paused.", null, LogTone.Neutral),
    };

    /// <summary>"You roll initiative." or "The goblin warrior is surprised!", with the d20 and modifier dimmed after it.</summary>
    private static LogLine Initiative(InitiativeRolled rolled, RunSnapshot snapshot)
    {
        var you = rolled.Creature == snapshot.PlayerId;
        var who = Capitalized(Name(rolled.Creature, snapshot));
        var text = rolled.Surprised
            ? $"{who} {Verb(you, "are", "is")} surprised!"
            : $"{who} {Verb(you, "roll", "rolls")} initiative.";
        var sign = rolled.Modifier < 0 ? "-" : "+";
        var detail = string.Create(CultureInfo.InvariantCulture, $"({rolled.D20} {sign} {Math.Abs(rolled.Modifier)} = {rolled.Total})");
        return new LogLine(text, detail, LogTone.Status);
    }

    private static string Verb(bool secondPerson, string you, string it) => secondPerson ? you : it;

    /// <summary>"the goblin warrior", from the creature's content name; "the creature" for one without a name.</summary>
    private static string Name(CreatureId id, RunSnapshot snapshot)
    {
        if (id == snapshot.PlayerId)
        {
            return "you";
        }

        var name = snapshot.Creatures.FirstOrDefault(c => c.Id == id)?.Name;
        return $"the {(name ?? "creature").ToLowerInvariant()}";
    }

    private static string Capitalized(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}
