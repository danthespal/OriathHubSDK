# Moving to SDK 1.0.0

OriathHub with SDK 1.0.0 does not load plugins that were built with an older SDK. This page lists what to change.

> A plugin built with SDK 1.0.0 also needs the OriathHub version that was released with it, or a newer one. An older OriathHub does not load it: its log says *Could not load file or assembly 'OriathHub.Core'*. Update OriathHub before you test, and do not publish the new version of your plugin before that OriathHub is out.

## In six steps

1. Put `OriathHub.Sdk.1.0.0.nupkg` in `SDK/`, delete the old one, and set `Version="1.0.0"` in the `.csproj`.
2. Describe your settings as a list. Change `void DrawSettings()` to `IEnumerable<PluginSetting> GetSettings()`, and return an [Avalonia component](avalonia-components.md) for every control. The same goes for `DrawDashboard()` and `DrawAdvancedSettings()`.
3. Delete `GetSearchableSettings()`. The search finds every setting by itself.
4. Move your ImGui windows to the page of your plugin, see [Windows over the game](#windows-over-the-game). ImGui is only for drawing over the game now.
5. Build, and replace what the compiler no longer finds with the tables below.
6. Optional: delete code that you no longer need, see [What got shorter](#what-got-shorter).

The host is now `OriathHub.Core.dll` instead of `OriathHub.dll`. This only matters when you name the DLL yourself, for example in an ILRepack target. Drawing in `DrawUI()` with `ImGui.GetBackgroundDrawList()` works as before.

## Settings

| Before | Now |
|---|---|
| `void DrawSettings()` with ImGui | `GetSettings()` |
| `void DrawDashboard()`, `void DrawAdvancedSettings()` with ImGui | The same names, but they return `IEnumerable<PluginSetting>` |
| `ImGui.Checkbox` | `SwitchSetting` |
| `ImGui.SliderInt`, `SliderFloat`, `DragInt`, `InputInt` | `SliderSetting`, with `LowestTyped` and `HighestTyped` for values the slider does not reach |
| `ImGui.Combo`, `ImGuiHelper.EnumComboBox` | `ChoiceSetting` |
| `ImGui.InputText` | `TextSetting` |
| `ImGui.ColorEdit4` | `ColorSetting` |
| `ImGuiHelper.HotkeyComboBox` | `KeySetting` |
| `ImGui.Button` | `ButtonSetting` |
| `ImGui.BeginTable` with rows the user can change | `TableSetting<T>` |
| `ImGui.BeginTabBar` | `TabsSetting` |
| `SettingsUi`-like cards, `ImGuiHelper.CardScope` | The first text of every setting: settings with the same one are in one box |
| `ImGuiHelper.HelpInline`, `Info` | `Hint` of the setting, or a `NoteSetting` |
| `GetSearchableSettings()`, `SettingSearchEntry` | Nothing. For other search words, use `Keywords` |
| `settings.Mouse.Draw()` | `settings.Mouse.GetSettings("Mouse")`, see [Mouse control](api/drawing-and-input.md#choosing-how-the-mouse-moves) |

`Core.OHSettings.WindowLayout`, `WindowLayoutKind` and `PluginHostApi.SearchText` are gone too. There is only one window, and its search does not ask plugins.

## Windows over the game

A window that you made with `ImGui.Begin` goes to the **Dashboard** of your plugin. Describe it in `DrawDashboard()`, in the same way as settings. See the [example](examples.md#show-live-values), and [Avalonia components](avalonia-components.md) for a picture and the code of each one.

| Before | Now |
|---|---|
| `ImGui.Text` with a value to read | `FactsSetting`, or `NoteSetting` for a longer text |
| A text that the player needs while playing | `ImGui.GetBackgroundDrawList().AddText(...)` |
| `ImGui.BeginTable` that only shows something | `ListSetting` |
| `ImGui.ProgressBar` | `ProgressSetting` |
| `ImGui.Button` | `ButtonSetting`, or `ListCell.Button` in a table |
| A control that the player needs while playing | A key, chosen with a `KeySetting` |
| `ImGui.Image` | `ImGui.GetBackgroundDrawList().AddImage(...)` |
| `ImGuiHelper.EnumComboBox`, `IEnumerableComboBox`, `NonContinuousEnumComboBox` | `ChoiceSetting` |
| `ImGuiHelper.HotkeyComboBox` | `KeySetting` |
| `ImGuiHelper.ToolTip`, `HelpMarker`, `HelpInline`, `Info` | `Hint` of the setting, or a `NoteSetting` |
| `ImGuiHelper.SectionHeader`, `CardScope` | The first text of every setting |
| `ImGuiHelper.TableRowLabel`, `LabelValueRow`, `DisplayFloatWithInfinitySupport`, `StatsWidget`, `IntPtrToImGui` | `FactsSetting` or `ListSetting` |
| `ImGuiHelper.DisplayTextAndCopyOnClick`, `DrawDisabledButton` | `ButtonSetting`. Leave it out of the list while it can do nothing |
| `ImGuiHelper.TransparentWindowFlags` | Delete it together with the window |
| `ToImGui()` and `SkipImGuiReflection` of `RemoteObjectBase` | Delete them. [Memory Lab](memory-lab.md) shows live game data |

## Drawing over the game

| Before | Now |
|---|---|
| `GridDeltaToMapPixels(delta, height, diagonal, scale)` | `GridDeltaToMapPixels(delta, height, map.Zoom)` |
| `LargeMapHelper.ComputeAutoScale` for places on the map | Delete it. The new method needs no correction |
| `LargeMapHelper.ComputeAutoScale` for the size of icons and text | `ImGuiHelper.Scaled(size)`, or a size in the settings. The sizes are not the same as before, so check them in the game |
| `LargeMapHelper.CameraAngle`, `MapScaleDivisor`, `WorldToGridHeightFactor` | Delete them together with your own projection. To put height into a map texture, use `MapHeightToGridFactor` |

Did your plugin have a setting to correct the scale of the large map? Remove it with the old method: the new one is right at every window size.

## Game data

| Before | Now |
|---|---|
| `AreaInstance.EntityCaches`, `DisappearingEntity` | `AreaInstance.AwakeEntities`. The host removes entities that are gone |
| `GameUi.WorldMapPanel` | `GameUi.CheckpointTravelPanel`, the same panel |
| `Actor.Animation` | `Actor.AnimationName` or `Actor.AnimationId`. The old numbers did not survive game patches |

`Core.Initialize()`, `GameProcess.Candidates` and `GameProcess.SelectCandidate` were only for the host, and plugins can no longer call them. So were the types in `OriathHub.Desktop`.

## What got shorter

These still work the old way. The new way is less code, and cleans up after an error too.

| Before | Now |
|---|---|
| Empty `OnEnable`, `OnDisable`, `DrawUI` and `SaveSettings` | Leave them out. Only `Name` and `Description` are required |
| A `FileInfo` and `JsonHelper.CreateOrLoadJsonFile<MySettings>(file)` | `LoadSettings<MySettings>()` |
| `JsonHelper.SaveToFile(settings, file)` | `SaveSettings(settings)` |
| A field for a lease, and `Dispose()` in `OnDisable` | `TrackDisposable(ImportantUiElements.RequestVisibleStashItems())` |
| A field for a coroutine, and `Cancel()` in `OnDisable` | `StartCoroutine(...)` |

`LoadSettings` uses `config/settings.json` next to your DLL. If your plugin saves to another file in the `config` folder, pass its name: `LoadSettings<MySettings>("my-plugin.json")`. If it saves somewhere else, keep `JsonHelper`. Otherwise your users lose their settings.
