# Plugin lifecycle

Your plugin is one `sealed` class that derives from `OriathHub.Plugin.PluginBase`. OriathHub makes it, calls its methods, and cleans up after it.

## What runs when

```text
OriathHub starts, or the user presses Reload
  └─ constructor          keep it empty
       │
  turned on (or it was on last time)
  └─ OnEnable             load settings, start coroutines, ask for extra data
       │
       ├─ every frame:    events for coroutines, then DrawUI
       ├─ window open:    GetSettings, DrawDashboard, DrawAdvancedSettings
       ├─ window hidden:  SaveSettings
       │
  turned off, or Reload
  ├─ SaveSettings
  ├─ OnDisable            free textures, stop timers, clear lists
  └─ OriathHub ends your coroutines, leases and mouse session

  OriathHub closes
  └─ SaveSettings         OnDisable does not run, because the whole program ends
```

Everything runs on one thread, the render thread. While your code runs, nothing is drawn, so never wait in it for a file, the internet or a `Thread.Sleep`. Start a `Task` for that, and only use its result here.

## The methods

Only `Name` and `Description` are required. Override what you need, and leave out the rest.

| Member | Use it to |
|---|---|
| `Name`, `Description` | Say what the plugin is. Shown in the **Plugins** tab. |
| `Author`, `Version` | Shown on the page of the plugin. |
| `Icon` | Give the plugin its own picture, see [below](#give-your-plugin-an-icon). |
| `OnEnable(bool isGameOpened)` | Load settings, start coroutines and load textures. `isGameOpened` is `true` when the game is already running. |
| `DrawUI()` | Draw over the game. This is the only place for ImGui, and only [for drawing](api/drawing-and-input.md#drawing), not for windows or controls. Runs every frame, so stop early when there is nothing to draw. |
| `GetSettings()` | Return the [Avalonia components](avalonia-components.md) for the settings, and OriathHub shows them. Do not use ImGui in it. |
| `DrawDashboard()`, `DrawAdvancedSettings()` | Describe two more tabs for the page, in the same way. Live values and buttons go on the dashboard. |
| `SaveSettings()` | Save the settings. OriathHub calls it when its window is hidden, before `OnDisable`, and when it closes. You never have to call it. |
| `OnDisable()` | Release what OriathHub does not know about, see [below](#clean-up). |

With *Hide when game is in background* on, `DrawUI()` does not run while another program is in front. Work that has to go on belongs in a coroutine.

These are there for you to call:

| Member | What it does |
|---|---|
| `DllDirectory` | The folder of your plugin. Build all paths from it. It is not known yet for a `static` field. |
| `LoadSettings<T>()`, `SaveSettings(object)` | Load and save a class, see [Settings](#settings). |
| `StartCoroutine(routine, name)` | Start a coroutine that ends with the plugin, see [Coroutines](#coroutines-and-events). |
| `TrackDisposable(thing)` | Dispose something when the plugin is turned off, for example a [lease](gotchas.md#some-data-requires-an-opt-in-lease). |
| `StartMouse(settings, out problem)` | Move the mouse and click, see [Mouse control](api/drawing-and-input.md#mouse-control). |
| `FoldWindow()` | Fold the OriathHub window to its title bar until you dispose the result, see [Fold the OriathHub window](api/drawing-and-input.md#fold-the-oriathhub-window). |

## Settings

Put what you want to keep in a class with public fields. Load it in `OnEnable`, and save it in `SaveSettings`:

```csharp
public sealed class MySettings
{
    public bool ShowBars = true;
    public int Width = 80;
    public Vector4 Color = new(0.2f, 0.8f, 0.2f, 1f);
}

private MySettings settings = new();

public override void OnEnable(bool isGameOpened) => settings = LoadSettings<MySettings>();

public override void SaveSettings() => SaveSettings(settings);
```

- They are in `config/settings.json` in the folder of your plugin. Pass a file name to use more than one file.
- Without a file, you get the default values. A file that is broken is set aside, and you get the default values too.
- A new field has its default value for users who already have a file. A renamed field loses what they set.
- A list is loaded as it was saved. The items that your class starts with are only there for new users.

## Coroutines and events

A coroutine is a method that waits for something without stopping the rest. Use one to react to an event of OriathHub:

```csharp
using Coroutine;
using OriathHub.CoroutineEvents;

public override void OnEnable(bool isGameOpened) => StartCoroutine(OnAreaChanged(), "MyPlugin.AreaChanged");

private IEnumerator<Wait> OnAreaChanged()
{
    while (true)
    {
        yield return new Wait(RemoteEvents.AreaChanged);
        seenMonsters.Clear();   // runs once in every new area
    }
}
```

- `yield return new Wait(event)` waits for an event, and `yield return new Wait(2.5)` for 2.5 seconds.
- The coroutine ends when the plugin is turned off. To end it earlier, keep what `StartCoroutine` returns, and call `Cancel()`.
- Always use `StartCoroutine`. One from `CoroutineHandler.Start(...)` goes on after the plugin is gone. If you need such an overload, pass its result to `TrackCoroutine(...)`.
- `AreaChanged` does not come for the area the player is already in when the plugin is turned on.

All events are in the [API reference](api/core.md#coroutine-events).

## Clean up

OriathHub ends what you started with `StartCoroutine`, `TrackCoroutine`, `TrackDisposable`, `StartMouse` and `FoldWindow`, also when your `OnDisable` throws. The rest is yours:

| You used | In `OnDisable` |
|---|---|
| A texture | `Core.Overlay.RemoveImage(key)` |
| An event with `+=` | `-=` |
| A `Timer`, `HttpClient`, file or other `IDisposable` | Nothing when you passed it to `TrackDisposable`, else `Dispose()` |
| A thread or a long `Task` | Tell it to stop |
| Lists of entities or items | `Clear()` |

When something is left, **Reload** still loads the new version, but the old one stays in memory until OriathHub closes.

## Textures

```csharp
private string IconPath => Path.Combine(DllDirectory, "textures", "icon.png");

// Loads it the first time, and gives you the same one after that
Core.Overlay.AddOrGetImagePointer(IconPath, false, out var icon, out var width, out var height);
ImGui.GetBackgroundDrawList().AddImage(icon, new Vector2(20, 20), new Vector2(20 + width, 20 + height));

public override void OnDisable() => Core.Overlay.RemoveImage(IconPath);
```

See [Drawing](api/drawing-and-input.md#textures) for pictures from memory.

## Give your plugin an icon

The OriathHub window shows a small picture for every plugin, on the **Plugins** and **Marketplace** tabs. Override `Icon` to give yours its own; without it, the window shows a default picture.

```csharp
public override PluginIcon Icon { get; } = new()
{
    Lines = "M4 5h16v14h-16z M8 9h8",
    AccentLines = "M8 14h5",
};
```

An icon is made of SVG path data: the text in the `d` attribute of a `<path>`. The window draws it in the colors of the player's style, so there is no file to ship and it is sharp at every size.

| Member | What it draws |
|---|---|
| `Fill` | Filled shapes |
| `Lines` | Lines and outlines |
| `AccentFill` | Filled shapes in the accent color, for the part that stands out |
| `AccentLines` | Lines in the accent color, a little thicker |
| `Width`, `Height` | The space the paths are drawn in, 24 by 24 by default. Use the last two numbers of the `viewBox` of your SVG file |

- All parts are optional, and one can hold several paths: put them one after the other.
- The `viewBox` has to start at `0 0`, and `transform` is not supported. Export the picture with plain paths.
- The accent color shows only while the plugin is on.
- The picture is shown 44 by 28 and 80 by 47 pixels large. Keep it simple; one of 96 by 56 fills both best.
- When the path data is wrong, the window shows the default picture and writes the reason to `oriathhub.log`.
- The Marketplace shows your icon once the plugin is installed. Before that it shows the default picture, because the icon is in your DLL.

## Errors

When one of your methods throws, OriathHub goes on. The error is in `oriathhub.log` and on the page of your plugin, and the same error is only written once. `DrawUI` still stops at that point in every frame, so handle what you expect to go wrong.

`Console.WriteLine` goes nowhere, because OriathHub has no console. Use `Log.Info("text", Name)` from `OriathHub.Utils`.
