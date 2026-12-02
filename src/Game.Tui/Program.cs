using Game.Content;
using Game.Core;
using Game.Tui;
using Game.Tui.Creation;
using Game.Tui.Input;
using Game.Tui.Launch;
using Terminal.Gui.App;

// Usage: Game.Tui [--seed <number>]. Without --seed the player is offered seed entry or a random seed.
ulong? seed = SeedArguments.Parse(args);

// Content is loaded and validated before the UI starts: bad data stops the game here, never mid-run.
var content = StartupContent.Load(StarterContent.Directory, Console.Error);
if (content is null)
{
    return 1;
}

using var app = Application.Create().Init();

// The seed, then the character: backing out of character creation returns to the seed (or quits, given --seed).
var seedFromArguments = seed is not null;
Character? character = null;
while (character is null)
{
    seed = seedFromArguments ? seed : SeedDialog.Ask(app);
    if (seed is null)
    {
        return 0;
    }

    character = CharacterCreationDialog.Ask(app, content);
    if (character is null && seedFromArguments)
    {
        return 0;
    }
}

// The keys come from the player's keybindings file, if there is one; a bad file is reported, not fatal.
var keys = KeyBindings.DefaultPath is { } path ? KeyBindings.Load(path) : new KeyBindingsResult(KeyBindings.Default, []);
var chorded = KeyboardDetection.Chorded(app);
StartupNotice.Show(app, chorded, keys);

using var window = new GameWindow(app, Run.Create(seed!.Value, setup: null, content, character), keys.Bindings, chorded);
app.Run(window);
return 0;
