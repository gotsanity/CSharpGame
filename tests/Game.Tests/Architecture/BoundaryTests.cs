using System.Reflection;
using Game.Core;
using Game.Tui.Input;

namespace Game.Tests.Architecture;

/// <summary>
/// Project boundaries from ADR-0003. Wall-clock and ambient-randomness APIs are banned in Game.Core at
/// build time (src/Game.Core/BannedSymbols.txt), and Terminal.Gui is a private package of Game.Tui, so other
/// projects cannot compile against it. These tests pin the assembly-level boundaries.
/// </summary>
public class BoundaryTests
{
    [Fact]
    public void The_simulation_references_neither_the_front_end_nor_Terminal_Gui()
    {
        var references = typeof(Run).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

        Assert.DoesNotContain("Game.Tui", references);
        Assert.DoesNotContain(references, IsTerminalGui);
    }

    [Fact]
    public void The_simulation_takes_content_as_its_own_model_and_never_references_the_loader()
    {
        var references = typeof(Run).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

        Assert.DoesNotContain("Game.Content", references);
        Assert.DoesNotContain("System.Text.Json", references);
    }

    [Fact]
    public void The_front_end_exposes_no_Terminal_Gui_types_in_its_public_surface()
    {
        const BindingFlags visible = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var leaks =
            from type in typeof(InputTranslator).Assembly.GetExportedTypes()
            from used in SignatureTypes(type, visible)
            where IsTerminalGui(used.Assembly.GetName().Name)
            select $"{type.FullName} exposes {used.FullName}";

        Assert.Empty(leaks);
    }

    private static IEnumerable<Type> SignatureTypes(Type type, BindingFlags flags)
    {
        if (type.BaseType is { } baseType)
        {
            yield return baseType;
        }

        foreach (var face in type.GetInterfaces())
        {
            yield return face;
        }

        foreach (var member in type.GetMembers(flags))
        {
            var types = member switch
            {
                FieldInfo f => [f.FieldType],
                PropertyInfo p => [p.PropertyType],
                EventInfo e => [e.EventHandlerType!],
                MethodBase m => m.GetParameters().Select(p => p.ParameterType)
                    .Concat(m is MethodInfo mi ? [mi.ReturnType] : []),
                _ => Enumerable.Empty<Type>(),
            };

            foreach (var t in types)
            {
                yield return t;
            }
        }
    }

    private static bool IsTerminalGui(string? assemblyName) =>
        assemblyName is not null && assemblyName.StartsWith("Terminal.Gui", StringComparison.Ordinal);
}
