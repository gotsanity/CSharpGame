using Game.Core;

namespace Game.Tests.Architecture;

/// <summary>
/// Project boundaries from ADR-0003. Wall-clock and ambient-randomness APIs are banned in Game.Core at
/// build time (src/Game.Core/BannedSymbols.txt); these tests pin the assembly-level boundaries.
/// </summary>
public class BoundaryTests
{
    [Fact]
    public void The_simulation_references_neither_the_front_end_nor_Terminal_Gui()
    {
        var references = typeof(Run).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

        Assert.DoesNotContain("Game.Tui", references);
        Assert.DoesNotContain(references, name => name!.StartsWith("Terminal.Gui", StringComparison.Ordinal));
    }

    [Fact]
    public void Terminal_Gui_does_not_flow_to_projects_that_reference_the_front_end()
    {
        // The tests reference Game.Tui; Terminal.Gui is PrivateAssets="all" there, so it must not be copied here.
        Assert.False(File.Exists(Path.Combine(AppContext.BaseDirectory, "Terminal.Gui.dll")));
    }
}
