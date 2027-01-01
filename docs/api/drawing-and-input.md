# Drawing, keys and the mouse

Drawing over the game, textures, hotkeys, and moving the mouse. Part of the [API reference](../api-overview.md).

**On this page:** [Drawing](#drawing) · [Drawing helpers](#drawing-helpers) · [Input](#input) · [Mouse control](#mouse-control)

## Drawing

Draw over the game in `DrawUI()`, with the draw lists of ImGui. 0, 0 is the left top corner of the game window. Everything the SDK gives you to draw at, such as `TryWorldToScreen` and `UiElementBase.Position`, already uses these coordinates.

> **ImGui is only for this.** Do not make windows or controls with it: no `ImGui.Begin`, `Text`, `Button`, `Checkbox` or `BeginTable`. Everything the player reads or changes goes on the page of your plugin, made of [Avalonia components](../avalonia-components.md).

```csharp
var draw = ImGui.GetBackgroundDrawList();
draw.AddCircleFilled(screenPos, 6f, 0xFF00FF00);
draw.AddText(screenPos, 0xFFFFFFFF, "Label");

// Colors are packed ABGR: 0xAABBGGRR
uint red   = 0xFF0000FF;
uint green = 0xFF00FF00;
uint white = 0xFFFFFFFF;
```

| Method of the draw list | Draws |
|---|---|
| `AddText` | One text. `ImGui.CalcTextSize(text)` gives its size, for example to center it |
| `AddLine`, `AddPolyline` | Lines |
| `AddRect`, `AddCircle`, `AddTriangle` | The edge of a shape |
| `AddRectFilled`, `AddCircleFilled`, `AddTriangleFilled` | A filled shape. Put one behind a text to make it easy to read |
| `AddImage` | A picture, see [Textures](#textures) |

`ImGui.GetForegroundDrawList()` has the same methods, and draws on top of the background list. What you draw cannot be clicked: the mouse goes to the game.

### Textures

Texture loading is provided by the overlay itself (inherited from `ClickableTransparentOverlay`). `Core.Overlay` exposes three methods — each call after the first with the same key just returns the cached handle:

| Method | Loads from | Out params |
|---|---|---|
| `AddOrGetImagePointer(string filePath, bool srgb, out IntPtr handle, out uint width, out uint height)` | a file on disk (the path doubles as the cache key) | handle + pixel dimensions |
| `AddOrGetImagePointer(string name, Image<Rgba32> image, bool srgb, out IntPtr handle)` | an in-memory `SixLabors.ImageSharp` image (you supply the key) | handle only |
| `RemoveImage(string key)` → `bool` | — | returns `true` if a cached texture was removed |

Call these on the render thread (from `DrawUI`, `OnEnable`, or a coroutine). Free every texture you loaded in `OnDisable`; the host does not do it for you.

```csharp
// From disk — the path is both the source and the cache key.
Core.Overlay.AddOrGetImagePointer("path/to/icon.png", false, out var ptr, out var w, out var h);
ImGui.GetBackgroundDrawList().AddImage(ptr, position, position + new Vector2(w, h));

// From memory — supply your own key, e.g. a procedurally generated image.
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
Image<Rgba32> image = /* build or decode an image */;
Core.Overlay.AddOrGetImagePointer("my-generated-texture", image, false, out var genPtr);

// Free in OnDisable, using the same key you loaded with:
Core.Overlay.RemoveImage("path/to/icon.png");
Core.Overlay.RemoveImage("my-generated-texture");
```

## Drawing helpers

`OriathHub.Utils.ImGuiHelper` has small helpers for drawing over the game.

```csharp
// A color from red, green, blue and opacity, 0 to 255
uint green = ImGuiHelper.Color(0, 255, 0, 255);

// The same from the Vector4 of a ColorSetting
uint chosen = ImGuiHelper.Color(settings.TextColor);

// The edge of a box, and a text at a place in the game world
ImGuiHelper.DrawRect(position, size, 255, 255, 0);
ImGuiHelper.DrawText(worldPosition, "Label");

// A size for 100%, changed to the UI scale of the user
ImGui.GetBackgroundDrawList().AddCircle(screenPos, ImGuiHelper.Scaled(24f), green);
```

Use `ImGuiHelper.Scaled` for sizes and distances of what you draw at a fixed place on the screen, so it grows with the UI scale of the user. Sizes that come from the font are already scaled. Do not use it for places in the world or on the map.

To unpack a color, use `ImGui.ColorConvertU32ToFloat4(color)`. `ImGuiHelper.Color(uint)` reads the value as ARGB (`0xAARRGGBB`), so it swaps red and blue on a color packed for ImGui.

## Input

**Global hotkeys** — fire even while the game window is focused:

```csharp
using ClickableTransparentOverlay.Win32;
using OriathHub.Utils;

private bool f5WasDown;

if (FocusHelper.IsGameForeground() && HotkeyHelper.IsPressedOnce(VK.F5, ref f5WasDown))
    settings.Show = !settings.Show;
```

Use `HotkeyHelper.IsPressedOnce` for toggles and other one-shot actions. Use `HotkeyHelper.IsPressed` only for behavior that should intentionally continue while the key is held, or `IsPressedAndNotTimeout(key, timeout = 100)` to repeat at most once per `timeout` milliseconds. None of them checks focus, so add your own gate as above.

**Sending key-up messages** — available through `OriathHub.Utils.MiscHelper`, but use it only for plugins whose explicit purpose is automation:

```csharp
using ClickableTransparentOverlay.Win32;
using OriathHub.Utils;

bool sent = MiscHelper.KeyUp(VK.F1);
```

`MiscHelper.KeyUp` is rate-limited by the host settings and returns `false` in controller mode.

**Moving and clicking the mouse** — see [Mouse control](#mouse-control).

**Where the mouse is** — `ImGui.GetIO().MousePos`, in the same coordinates as everything you draw. Use it to show more about what the mouse points at.

**Configurable hotkey** — store a `VK` in settings and describe a picker in `GetSettings`:

```csharp
public VK Hotkey;   // a settings field; default(VK) means "no hotkey"

yield return new KeySetting("Keys", "Hotkey", settings.Hotkey, key => settings.Hotkey = key) { CanClear = true };
```

`HotkeyHelper.IsUnset(key)` tells whether a hotkey is assigned, and `HotkeyHelper.DisplayName(key)` returns its label.

## Mouse control

*(SDK 0.42.0)* `StartMouse(...)` on `PluginBase` lets your plugin move the mouse, click, drag, scroll and press keys. It sends ordinary Windows input and never touches the game process.

> Automated input can break the game's rules and put the user's account at risk. Keep it off until the user turns it on, and say so on your settings page.

```csharp
using OriathHub.Utils;

public sealed class MySettings
{
    public MouseSettings Mouse = new();   // saved with the rest of your settings
}

private void StartSorting()
{
    if (StartMouse(settings.Mouse, out var problem) is not { } mouse)
    {
        status = problem;   // e.g. "Release the mouse buttons first."
        return;
    }

    StartCoroutine(Sort(mouse), "MyPlugin.Sort");
}

private IEnumerator<Wait> Sort(MouseSession mouse)
{
    using (mouse)
    {
        foreach (var item in itemsToMove)
        {
            foreach (var wait in mouse.Click(item.Position + (item.Size / 2f), modifier: VK.CONTROL))
                yield return wait;

            if (!mouse.IsActive)
            {
                status = mouse.StopReason;   // e.g. "Stopped by Esc."
                yield break;
            }
        }
    }

    status = "Done.";
}
```

Points are overlay coordinates, the same as ImGui's and `UiElementBase.Position`.

### Choosing how the mouse moves

| `MouseMovement` | What it does |
|---|---|
| `Jump` | Straight to the target in one step. The fastest, and the default. |
| `Natural` | Along a slightly curved path that starts and ends slowly. Easier to follow with the eyes. |

Set it in code with `settings.Mouse.Movement = MouseMovement.Natural`, pass it for a single step with `mouse.MoveTo(point, MouseMovement.Natural)`, or let the user choose:

```csharp
public override IEnumerable<PluginSetting> GetSettings()
{
    // Every mouse setting, in a box with the title "Mouse"
    foreach (var setting in settings.Mouse.GetSettings("Mouse"))
        yield return setting;
}
```

The sliders that only matter for `Natural` are there only while it is chosen.

| `MouseSettings` | Default | Meaning |
|---|---|---|
| `Movement` | `Jump` | How the cursor moves. |
| `Speed` | `1500` | Average speed of `Natural`, in pixels per second. |
| `SpeedVariationPercent` | `5` | Random range above and below `Speed`, sampled once per natural movement. |
| `Curve` | `15` | How far a `Natural` path may bow to a side, in percent of its length. `0` is a straight line. |
| `SettleMs` | `100` | Wait after the cursor arrives. The game clicks where it last saw the cursor move to, so a click that follows too soon lands on the old place. |
| `SettleVariationPercent` | `5` | Random range above and below `SettleMs`, sampled after each arrival. |
| `PressMs` | `50` | How long a button or key is held, and the wait after a click. |
| `PressVariationPercent` | `5` | Random range above and below `PressMs`, sampled separately for each hold or wait, including modifiers and scroll notches. |
| `LockPlayerMouse` | `false` | Block the player's own mouse while the session runs. Esc still stops it. |

The three variation fields were added in **SDK 0.43.0**. Each accepts 0 to 100 percent; values outside that range are clamped when used. Set one to `0` to keep that parameter fixed. `MouseSettings.GetSettings(section)` includes sliders for all three.

For example, `PressMs = 50` with `PressVariationPercent = 5` samples whole milliseconds from `48` to `52`: the ±2.5 ms range is rounded inward. The defaults sample speed from `1425` to `1575` px/s and settling time from `95` to `105` ms. Speed stays at least 1 px/s and waits stay nonnegative. Waits resume on frames, so actual elapsed time may be longer and small variations may take the same number of frames. Explicit `Pause(milliseconds)` calls keep their requested duration.

### What a session can do

The members in the first table take time. They return waits, and **do nothing until you hand the waits on** from a coroutine as above.

| Member | Description |
|---|---|
| `MoveTo(point, movement)` | Move to a point and wait `SettleMs`. |
| `Click(point, button, modifier)` | Move, then click, with a key held down if you give one. |
| `Press(button)` | Click where the cursor is. |
| `Drag(from, to, button, movement)` | Press at one point and release at another. |
| `Scroll(notches)` | Turn the wheel: above 0 scrolls up, below 0 scrolls down. |
| `PressKey(key)` | Press and release a key. |
| `Pause(milliseconds)` | Wait. Ends early when the session does. |

| Member | Description |
|---|---|
| `ButtonDown` / `ButtonUp` | Hold and release a button yourself. |
| `KeyDown` / `KeyUp` | Hold and release a key yourself, for example Shift over several clicks. |
| `IsActive` | `false` once the session ended. Every further step then does nothing. |
| `StopReason` | Why it ended by itself, ready to show to the user; otherwise `null`. |
| `Dispose()` | End it and let go of everything it holds. |

### When it stops

- Only one plugin can use the mouse at a time. `StartMouse` returns `null` with the reason when another one does, when a mouse button is down, when the game is in controller mode, or when neither the game nor OriathHub is in front.
- A session ends when the user presses Esc or moves the mouse, when the game loses focus, when a target is outside the game window, when another window covers the place to press or scroll (your own ImGui windows count), when your plugin is turned off or reloaded, and when it runs no step for 10 seconds. While you wait for the game, wait with `Pause`.
- It cannot know whether a click worked. Check the result in the game's own state before the next step, and stop when it is not what you expected.

## Fold the OriathHub window

*(SDK 1.1.0)* `FoldWindow()` on `PluginBase` folds the OriathHub window to its title bar, like a double click on that bar. Use it when the window can be in the way, for example when a button on your page starts something that clicks in the game. Dispose what it returns to open the window again:

```csharp
private IEnumerator<Wait> Sort(MouseSession mouse)
{
    using (mouse)
    using (FoldWindow())
    {
        foreach (var item in itemsToMove)
        {
            foreach (var wait in mouse.Click(item.Position + (item.Size / 2f)))
                yield return wait;
        }
    }   // the window opens again
}
```

When the work does not fit in one block, keep the result in a field and call `Dispose()` on it at the end.

- Folding takes a moment. The steps of a `MouseSession` that take time wait for it, so you need no pause of your own. `ButtonDown` does not wait.
- The user decides. When they have folded or hidden the window already, nothing happens, and `Dispose()` does not open it. When they open it while your plugin works, it stays open.
- When several plugins fold the window, it opens after the last one is done.
- OriathHub opens it again when your plugin is turned off or reloaded.
- `Cancel()` on a coroutine does not run its `using` blocks. Dispose the result yourself when you cancel one.
- The title bar stays on the screen. When it covers a target, a `MouseSession` still stops and says so.
- It does nothing during the first setup and the tour of the window.
