# Troubleshooting

Look in `oriathhub.log` first. It is next to `OriathHub.exe`, and has the reason for almost everything below. Errors of a plugin are also on its page in the **Plugins** tab.

## My plugin is not in the list

| Check | Why |
|---|---|
| Is the DLL at `Plugins\MyPlugin\MyPlugin.dll`, next to the `OriathHub.exe` you started? | The name of the DLL has to begin with the name of its folder. |
| Did the build copy it? | Without `OriathHubDir` the build only puts it in `bin`. See [Getting started](getting-started.md#2-build-it). |
| Does the log say *must contain exactly one sealed PluginBase subclass*? | The class of your plugin has to be `public sealed`, and there can only be one. |
| Does the log say *Failed to instantiate plugin*? | The constructor or a field of your class throws. Do the work in `OnEnable`. |
| Does the log say *Could not load file or assembly 'OriathHub.Core'*? | Your OriathHub is older than SDK 1.0.0. Update OriathHub. |
| Does the log say *Failed to load plugin*? | Read the rest of the line. Often a DLL is missing, see [Dependencies](gotchas.md#adding-a-third-party-dependency), or the plugin was built with an SDK before 1.0.0. |

A new plugin starts turned off. Turn it on with the switch next to its name.

## My plugin draws nothing

| Check | Why |
|---|---|
| Is the player in an area? | Outside of one, most data is empty. Before you check the game state, draw a test text with `ImGui.GetBackgroundDrawList()`. |
| Is the game or OriathHub in front? | With *Hide when game is in background* on, `DrawUI` does not run. |
| Do you draw at the place on the monitor? | 0, 0 is the left top corner of the **game**, not of the screen. Do not add `WindowArea.Left` or `Top`. |
| Is there an error on the page of your plugin? | `DrawUI` stops at the first error, in every frame. |

## The data is empty or wrong

| You see | Why |
|---|---|
| `VisibleStashItems`, `AtlasMapsNodesUiElements` or `SanctumRoomsByLayer` is always empty | They need a [lease](gotchas.md#some-data-requires-an-opt-in-lease). |
| `TryGetComponent` returns `false` | This entity does not have that component. `entity.ComponentNames` has the ones it does. |
| A dead or far away monster stays on the screen | Check `entity.IsValid`, `EntityState` and `Life.IsAlive`. |
| Markers appear on the wrong side of the screen | Use `TryWorldToScreen`, and draw nothing when it returns `false`. The place is behind the camera then. |
| Markers on the large map are a little off | Use `map.Center + map.Shift + map.DefaultShift`, and `Zoom` without any correction. See [Large map](api/ui-panels.md#draw-on-the-large-map-and-the-minimap). |
| `EntitiesAddedThisFrame` misses some | It only has new ones. Begin with [`GetAwakeEntitiesSnapshot()`](examples.md#follow-new-entities). |
| Data that you read yourself is wrong since a game patch | Your offsets moved. Find them again with [Memory Lab](memory-lab.md). |

## Settings

| You see | Why |
|---|---|
| Changes are lost | Override `SaveSettings()`, and save the same object that `GetSettings()` changes. |
| The page has an error about a label | Two settings in one section have the same name. |
| The page is empty | Return your settings from `GetSettings()`. ImGui does not draw on the page: use the [Avalonia components](avalonia-components.md). |
| A setting does not come back after a restart | Only public fields and properties are saved, and a renamed field starts at its default value. |

## Speed and reloading

| You see | Why |
|---|---|
| The game or the overlay is slow while the plugin is on | Test cheap things first (`IsValid`, `EntityType`), and call `TryGetComponent` once per component and frame. Do not search the UI in every frame. See [Gotchas](gotchas.md#drawui-runs-every-rendered-frame). |
| Everything stops for a moment | Something in `DrawUI`, a coroutine or a setting waits for a file or the internet. Do that in a `Task`, and only use the result in `DrawUI`. |
| **Reload** runs the old code | Check that the build copied the new DLL. |
| Memory grows with every **Reload** | Something still holds the old plugin: a static event, a timer or a thread. End it in `OnDisable`. |

## Building

| You see | Why |
|---|---|
| `Unable to find package OriathHub.Sdk` | The version in the `.csproj` has to be the same as the file in `SDK/`, and `nuget.config` has to be next to the project. |
| New members of the SDK are missing after an update with the same version | NuGet kept the old package. See [Updating](gotchas.md#updating-to-a-newer-sdk-package). |
| Warning `CA1416` | Use `net10.0-windows`, not `net10.0`. |
| Warning `NU1902` or `NU1903` | See [ImageSharp](gotchas.md#imagesharp-audit-warnings-nu1902--nu1903). |
| *Cannot be built* in the Marketplace | See [what it checks](getting-started.md#share-it-on-the-marketplace). |
