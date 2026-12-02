using Game.Core;
using Game.Tui;
using Game.Tui.Launch;
using Terminal.Gui.App;

// Usage: Game.Tui [--seed <number>]. Without --seed the player is offered seed entry or a random seed.
ulong? seed = SeedArguments.Parse(args);

using var app = Application.Create().Init();

seed ??= SeedDialog.Ask(app);
if (seed is null)
{
    return 0;
}

using var window = new GameWindow(app, Run.Create(seed.Value));
app.Run(window);
return 0;
