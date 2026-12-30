# The host: `Core`, events and logging

The start of everything a plugin reads, and what the host does for you. Part of the [API reference](../api-overview.md).

**On this page:** [Core entry points](#core-entry-points) · [Process and window state](#process-and-window-state) · [Game state guard](#game-state-guard) · [Coroutine events](#coroutine-events) · [Logging](#logging) · [Files](#files) · [Focus helpers](#focus-helpers) · [Plugin metadata](#plugin-metadata) · [Plugin manager](#plugin-manager) · [Profiling](#profiling)

## Core entry points

| Member | Type | Description |
|---|---|---|
| `Core.Process` | `GameProcess` | Process/window state and the raw memory-read facade. |
| `Core.States` | `GameStates` | The state machine — `GameCurrentState`, `InGameStateObject`, `AreaLoading`. |
| `Core.Overlay` | `OriathOverlay` | What is drawn over the game — texture loading and window area. |
| `Core.OHSettings` | `State` | The host's own settings, shared with the host settings window. Treat as read-only: its members are public fields, so a write changes live host behaviour for every plugin and is saved to the user's config. |
| `Core.CurrentAreaLoadedFiles` | `LoadedFiles` | All game files preloaded for the current area. |
| `Core.Prices` | `PriceService` | Shared, cache-backed item prices. Price against the global `Core.Prices.League`. |
| `Core.CoroutinesRegistrar` | `List<ActiveCoroutine>` | Coroutines that the host shows in its diagnostics. Only use it on the render thread (`DrawUI`, coroutines). It does not end a coroutine: start yours with `StartCoroutine(...)` on `PluginBase` for that. |
| `Core.IsControllerMode` | `bool` | `true` while the game uses its gamepad UI. Detected every frame. See [Controller mode](ui-panels.md#controller-mode). |
| `Core.GetVersion()` | `string` | OriathHub version string. |

## Process and window state

`Core.Process` (`GameProcess`) exposes the current game process state and the raw memory-read facade.

| Member | Type | Description |
|---|---|---|
| `Pid` | `uint` | Game process ID, or `0` when the game is detached. |
| `Foreground` | `bool` | `true` when the game window is the foreground window. Sampled about once per second, so it can lag; use `FocusHelper.IsGameForeground()` to gate hotkeys and automation. |
| `WindowArea` | `Rectangle` | The inside of the game window. `Left` and `Top` are places on the monitor. The overlay lies exactly over this area, so in ImGui 0, 0 is the left top corner of the game: use only `Width` and `Height` to draw. |

For focus checks see [Focus helpers](#focus-helpers). For memory access see [Raw memory reads](raw-memory.md#read-a-struct).

## Game state guard

Most data only exists while in-game. Always check before reading:

```csharp
using OriathHub.RemoteEnums;

if (Core.States.GameCurrentState != GameStateTypes.InGameState)
    return;

var inGame = Core.States.InGameStateObject;
var area   = inGame.CurrentAreaInstance;   // entities, player, terrain
var world  = inGame.CurrentWorldInstance;  // world-to-screen matrix, area metadata
var ui     = inGame.GameUi;               // in-game UI panels
```

The current area name is always available, even on the loading screen:

```csharp
string areaName = Core.States.AreaLoading.CurrentAreaName;
```

**`AreaLoadingState` members:**

| Member | Type | Description |
|---|---|---|
| `CurrentAreaName` | `string` | Display name of the current area; updated when an area change completes. |
| `IsLoading` | `bool` | `true` while the area loading screen is shown. Updated every frame; `false` while the game is not attached. |
| `TotalLoadingScreenTimeMs` | `uint` | The game's cumulative loading-screen time for the session, in milliseconds. Advances only while loading and never resets — subtract two readings to time a load. |

```csharp
// Skip work (and noisy logs) while the loading screen is up.
if (Core.States.AreaLoading.IsLoading)
    return;
```

To react once per zone change, subscribe to `RemoteEvents.AreaChanged` (raised shortly after loading finishes) instead of polling `IsLoading`.

**`GameStates` members:**

| Member | Type | Description |
|---|---|---|
| `GameCurrentState` | `GameStateTypes` | Current game state, such as `InGameState` or `GameNotLoaded`. The Esc (pause) menu does not switch it to `EscapeState`; use `GameUi.IsEscapeMenuOpen`. |
| `InGameStateObject` | `InGameState` | In-game data root. Valid only while the in-game state exists. |
| `AreaLoading` | `AreaLoadingState` | Loading-screen state, including `CurrentAreaName`. |
| `AllStates` | `Dictionary<IntPtr, GameStateTypes>` | Known game-state addresses resolved by the host. Mostly useful for diagnostics. |

## Coroutine events

Subscribe in a coroutine started from `OnEnable`. Start it with `StartCoroutine(...)` (on `PluginBase`): the host then ends it when the plugin is turned off or reloaded. These are the events a plugin can wait on (all in `OriathHub.CoroutineEvents`):

| Event | Class | When it fires |
|---|---|---|
| `RemoteEvents.AreaChanged` | `RemoteEvents` | ~100 ms after zone-transition detection (loading screen finished). Preloads may not be ready yet. |
| `HybridEvents.PreloadsUpdated` | `HybridEvents` | After `Core.CurrentAreaLoadedFiles` finishes scanning the new area's files. |
| `OriathEvents.OnMoved` | `OriathEvents` | Game window moved or resized. |
| `OriathEvents.OnForegroundChanged` | `OriathEvents` | Game window gained or lost foreground. |
| `OriathEvents.OnClose` | `OriathEvents` | Game process is closing. |
| `OriathEvents.PerFrameDataUpdate` | `OriathEvents` | Once per frame, before rendering. Wait on this to refresh your own data ahead of `DrawUI`. |
| `OriathEvents.PostPerFrameDataUpdate` | `OriathEvents` | After `PerFrameDataUpdate`, as close to render as possible — for the freshest reads. |

> For most per-frame work you don't need these: `DrawUI` runs while the overlay renders and the host's parsed data (entities, player, deltas) is already refreshed by the time it's called. Use `PerFrameDataUpdate`/`PostPerFrameDataUpdate` only when you must do data work in a coroutine *before* drawing (e.g. to feed another coroutine).

```csharp
using Coroutine;
using OriathHub.CoroutineEvents;

public override void OnEnable(bool isGameOpened) => StartCoroutine(OnAreaChange(), "MyPlugin.AreaChange");

private IEnumerator<Wait> OnAreaChange()
{
    while (true)
    {
        yield return new Wait(RemoteEvents.AreaChanged);
        // If the plugin is enabled after the current area has already loaded,
        // this event will not fire once just for plugin startup.
        // clear per-area caches here
    }
}
```

## Logging

Use `OriathHub.Utils.Log` — the console is absent in Release builds, but `Log` writes to `oriathhub.log` next to the executable. It is safe to call from any thread, collapses consecutive duplicate messages, and moves the file to `oriathhub.log.old` at 5 MB.

```csharp
using OriathHub.Utils;

Log.Info("plugin started", this.Name);
Log.Warning("config not found, using defaults", this.Name);
Log.Error($"exception: {ex}", this.Name);
```

## Files

`LoadSettings<T>()` and `SaveSettings(object)` on `PluginBase` keep a class in `config/settings.json` next to your plugin. Pass a file name for a second file:

```csharp
settings = LoadSettings<MySettings>();
routes = LoadSettings<List<Route>>("routes.json");

SaveSettings(settings);
SaveSettings(routes, "routes.json");
```

- When there is no file, you get a new object with its default values, and the file is made.
- A file that is not valid JSON is renamed to `*.corrupt-<time>`, and you get the default values.
- A file that Windows does not let OriathHub read is left as it is, and you get the default values.
- Saving can throw, for example when the disk is full. The host catches and logs that when it calls your `SaveSettings()`. When you save at another moment, catch it yourself.

For a file at another place, use `OriathHub.Utils.JsonHelper`: `CreateOrLoadJsonFile<T>(FileInfo)` and `SaveToFile(object, FileInfo)`. `SaveToFile` does not make the folder.

## Focus helpers

```csharp
using OriathHub.Utils;

bool gameFocused      = FocusHelper.IsGameForeground();
bool gameOrHubFocused = FocusHelper.IsGameOrOverlayForeground();
```

| Method | Use for |
|---|---|
| `IsGameForeground()` | Hotkeys, gameplay actions and automation safety gates. Checked live on each call, unlike `Core.Process.Foreground`. |
| `IsGameOrOverlayForeground()` | Overlays that should hide in the background but stay visible while the user edits settings, so changes can be previewed live. |
| `ShouldDrawGameOverlayVisuals()` | The host's own gate: `false` only when the user turned on *Hide when game is in background* and neither window is focused. The host applies it before calling `DrawUI`, so you need it only when drawing from a coroutine. |

## Plugin metadata

```csharp
public override string Name        => "My Plugin";        // required
public override string Description => "Does X.";          // required
public override string Author      => "YourName";         // optional
public override string Version     => "1.2.3";            // optional

// Path to the plugin's folder — build the paths of your own files from this:
var texturePath = Path.Combine(DllDirectory, "textures", "icon.png");
```

## Plugin manager

`OriathHub.Plugin.PluginHostApi` lists, enables, reloads and unloads plugins. It exists for plugins that
manage other plugins, such as the marketplace; most plugins never need it. Every request runs on the
render thread at the start of the next frame, so read the result with `GetPlugins()` afterwards.

| Member | What it does |
|---|---|
| `GetPlugins()` | Every plugin folder as a `PluginSnapshot`, including those that failed to load (`LoadError`). |
| `SetPluginEnabled(id, enabled)` | Turns a plugin on or off. |
| `ReloadPlugin(id)`, `UnloadPlugin(id)`, `RescanPlugins()` | Reload one plugin, unload it, or load new folders. |
| `OpenPlugin(id)` | Goes to the plugin's page in the settings window. Shows the Avalonia window when it is hidden. (SDK 0.38.0) |
| `ReportUpdates(updates)` | Tells OriathHub which installed plugins have an update: folder name to new version. Replaces the previous report. The number is shown on the Marketplace tab. (SDK 0.38.0) |

`OriathHub.Plugin.IMarketplace` and the `Marketplace...` classes (SDK 0.45.0) describe the Marketplace tab of the
OriathHub window. OriathHub uses them only for the Plugins Marketplace itself; other plugins describe their settings
with `GetSettings()`.

## Profiling

The host already times each plugin's `DrawUI` in its Performance Profiler window. To time a section of your own, wrap it with `PerformanceProfiler.Profile` (namespace `OriathHub.Ui`). It returns `null` and records nothing while the window is hidden, so it is cheap to leave in.

```csharp
using (PerformanceProfiler.Profile(Name, "BuildPath"))
{
    // measured work
}
```
