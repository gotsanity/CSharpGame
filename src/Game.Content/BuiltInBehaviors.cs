using Game.Core;

namespace Game.Content;

/// <summary>
/// The behavior scripts the starter content refers to. Each one names an SRD trait or action that plain data
/// cannot express. They are registered now so the data can be validated; what each one does arrives with the
/// slice that needs it (combat, AI, light).
/// </summary>
internal static class BuiltInBehaviors
{
    public static IEnumerable<BehaviorScript> All { get; } =
    [
        new NamedScript("nimble-escape"),
        new NamedScript("pack-tactics"),
        new NamedScript("sunlight-sensitivity"),
    ];

    private sealed class NamedScript(string name) : BehaviorScript
    {
        public override string Name { get; } = name;
    }
}
