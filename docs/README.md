# OriathHub plugin documentation

You need the SDK package, these pages, and an OriathHub to test with. You do not need the source of OriathHub.

## New here? Read in this order

1. **[Getting started](getting-started.md)**: from an empty folder to a plugin that runs, in about ten minutes.
2. **[Plugin lifecycle](plugin-lifecycle.md)**: which method runs when, and what to do in it.
3. **[Avalonia components](avalonia-components.md)**: every control you can use, with a picture and its code.
4. **[Settings page](settings-page.md)**: how to put them together to a page that is easy to use.
5. **[Examples](examples.md)**: short code for the most common tasks, to copy.

Keep the [API reference](api-overview.md) open next to it. Prefer reading a complete plugin? See the [samples](../samples).

## Two places to show something

| What | Where | How |
|---|---|---|
| Settings, buttons, tables, values to read | The page of your plugin, in the OriathHub window | Return a list from `GetSettings()`, `DrawDashboard()` or `DrawAdvancedSettings()`. OriathHub makes the Avalonia controls. See [Avalonia components](avalonia-components.md) |
| Marks, bars, lines and short texts that belong to something in the game | Over the game | Draw in `DrawUI()` with `ImGui.GetBackgroundDrawList()`. See [Drawing](api/drawing-and-input.md#drawing) |

**ImGui is only for drawing over the game.** Do not make windows, buttons, texts or tables with it (`ImGui.Begin`, `ImGui.Text`, `ImGui.Button` and so on). The player finds everything they can read or change in one place, in one style, and in the search.

## I want to...

| ...do this | Read |
|---|---|
| draw something over a monster | [Example](examples.md#draw-over-monsters), sample [SampleMonsterOverlay](../samples/SampleMonsterOverlay) |
| draw on the large map or the minimap | [Large map and minimap](api/ui-panels.md#draw-on-the-large-map-and-the-minimap) |
| save settings, or let the user change them | [Example](examples.md#save-settings), [Settings page](settings-page.md), sample [SampleSettings](../samples/SampleSettings) |
| find a control: a switch, a slider, a table, tabs | [Avalonia components](avalonia-components.md), with a picture of each |
| show live values, a table or a button | [Example](examples.md#show-live-values), [Show values](settings-page.md#show-values) |
| react to a key | [Example](examples.md#react-to-a-key) |
| do something when the area changes | [Example](examples.md#do-something-in-every-new-area) |
| read the items in the stash or their prices | [Items and prices](api/items-and-prices.md), sample [SampleStashPricing](../samples/SampleStashPricing) |
| find out how to read something I see in the game | [Memory Lab](memory-lab.md): point at it, and copy the C# |
| read something the SDK does not have | [Raw memory](api/raw-memory.md), sample [SampleCustomMemory](../samples/SampleCustomMemory) |
| move the mouse or click | [Mouse control](api/drawing-and-input.md#mouse-control) |
| get the OriathHub window out of the way | [Fold the OriathHub window](api/drawing-and-input.md#fold-the-oriathhub-window) |
| use a NuGet package or a second project | [Dependencies](gotchas.md#adding-a-third-party-dependency) |
| find out why my plugin does not work | [Troubleshooting](troubleshooting.md) |
| update a plugin that was made for an older SDK | [Moving to SDK 1.0.0](migrating-to-1.0.md) |
| give my plugin to other people | [Marketplace](getting-started.md#share-it-on-the-marketplace), [release ZIP](distributing-as-release.md), [private plugin](private-plugins.md) |

## All pages

| Page | What is in it |
|---|---|
| [Getting started](getting-started.md) | Make, build, install and share a plugin. |
| [Plugin lifecycle](plugin-lifecycle.md) | The methods of `PluginBase`, coroutines, cleaning up, and the icon. |
| [Avalonia components](avalonia-components.md) | Every control for the page of your plugin, with pictures and code. |
| [Settings page](settings-page.md) | The rules of a page, the dashboard, tables, tabs and previews in detail. |
| [Examples](examples.md) | Short code for common tasks. |
| [API reference](api-overview.md) | Everything you can read, by topic. |
| [Memory Lab](memory-lab.md) | The window in OriathHub that shows live game data and writes the C# for it. |
| [Troubleshooting](troubleshooting.md) | What you see, why, and what to do. |
| [Gotchas](gotchas.md) | Details that surprise people: shared DLLs, dependencies, speed, leases, reloading. |
| [Moving to SDK 1.0.0](migrating-to-1.0.md) | What is gone, and what to use now. |
| [Distributing as a release ZIP](distributing-as-release.md) | Give out a plugin without its source. |
| [Publishing a private plugin](private-plugins.md) | Keep the repository private, and still let licensed users install it. |
