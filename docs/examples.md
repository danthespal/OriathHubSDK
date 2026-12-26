# Plugin examples

These examples are intentionally small. Copy the shape, then add only the state your plugin actually needs.

All examples assume your plugin class derives from `OriathHub.Plugin.PluginBase` and that you have these common imports:

```csharp
namespace MyCompany.MyPlugin
{
    using ImGuiNET;
    using OriathHub;
    using OriathHub.Plugin;
    using OriathHub.RemoteEnums;
    using OriathHub.RemoteEnums.Entity;
    using OriathHub.RemoteObjects.Components;
    using OriathHub.Utils;
    using System;
    using System.IO;
    using System.Numerics;
}
```

## Minimal plugin shell

Use this to confirm discovery, enable/disable, and rendering before adding game reads.

```csharp
public sealed class MyPlugin : PluginBase
{
    public override string Name => "My Plugin";
    public override string Description => "Minimal plugin shell.";
    public override string Author => "You";
    public override string Version => "1.0.0";

    public override void OnEnable(bool isGameOpened)
    {
        Log.Info($"enabled; game attached: {isGameOpened}", Name);
    }

    public override void OnDisable()
    {
    }

    public override void DrawSettings()
    {
    }

    public override void DrawUI()
    {
        if (ImGui.Begin("My Plugin"))
        {
            ImGui.Text($"OriathHub {Core.GetVersion()}");
            ImGui.Text($"Game attached: {Core.Process.Pid != 0}");
        }

        ImGui.End();
    }

    public override void SaveSettings()
    {
    }
}
```

## Settings stored next to the plugin

`DllDirectory` is set by the loader before your derived constructor body runs. Build all config and asset paths from it so reloads and copied plugin folders keep working.

```csharp
public sealed class MySettings
{
    public bool ShowWindow = true;
    public Vector4 TextColor = new(1f, 1f, 1f, 1f);
}

private MySettings settings = new();
private FileInfo SettingsFile => new(Path.Combine(DllDirectory, "config", "settings.json"));

public override void OnEnable(bool isGameOpened)
{
    settings = JsonHelper.CreateOrLoadJsonFile<MySettings>(SettingsFile);
}

public override void DrawSettings()
{
    ImGui.Checkbox("Show window", ref settings.ShowWindow);
    ImGui.ColorEdit4("Text color", ref settings.TextColor);
}

public override void SaveSettings()
{
    JsonHelper.SaveToFile(settings, SettingsFile);
}
```

## Guard game-state reads

Most game data only exists while the current state is `InGameState`. Bail early before reading the player, entities, world data, or UI panels.

```csharp
public override void DrawUI()
{
    if (Core.States.GameCurrentState != GameStateTypes.InGameState)
    {
        return;
    }

    var area = Core.States.InGameStateObject.CurrentAreaInstance;

    if (ImGui.Begin("Area summary"))
    {
        ImGui.Text($"Area level: {area.CurrentAreaLevel}");
        ImGui.Text($"Awake entities: {area.AwakeEntities.Count}");

        if (area.Player.TryGetComponent<Life>(out var life))
        {
            ImGui.Text($"HP: {life.Health.Current} / {life.Health.Total}");
        }
    }

    ImGui.End();
}
```

## Draw labels over rare monsters

Use `Render` for position, `ObjectMagicProperties` for rarity, and `TryWorldToScreen` for screen projection.

```csharp
public override void DrawUI()
{
    if (Core.States.GameCurrentState != GameStateTypes.InGameState)
    {
        return;
    }

    var inGame = Core.States.InGameStateObject;
    if (inGame.GameUi.IsAnyLargePanelOpen)
    {
        return;
    }

    var area = inGame.CurrentAreaInstance;
    var world = inGame.CurrentWorldInstance;
    var draw = ImGui.GetBackgroundDrawList();

    foreach (var entity in area.AwakeEntities.Values)
    {
        if (!entity.IsValid || entity.EntityType != EntityTypes.Monster)
        {
            continue;
        }

        if (!entity.TryGetComponent<ObjectMagicProperties>(out var magic) ||
            magic.Rarity != Rarity.Rare)
        {
            continue;
        }

        if (!entity.TryGetComponent<Render>(out var render))
        {
            continue;
        }

        if (world.TryWorldToScreen(render.WorldPosition, out var screen))
        {
            draw.AddText(screen, ImGuiHelper.Color(255, 220, 80, 255), "Rare");
        }
    }
}
```

## Draw monster movement paths

Use `Pathfinding` to draw a line from each moving monster to where it is heading. `PathWorldPositions` is
stored destination-first (index `0` is the destination), already converted to world space, so each point
projects straight through `TryWorldToScreen`. Use the monster's world Z as the projection height for every
point (the path is 2-D).

```csharp
public override void DrawUI()
{
    if (Core.States.GameCurrentState != GameStateTypes.InGameState)
    {
        return;
    }

    var inGame = Core.States.InGameStateObject;
    if (inGame.GameUi.IsAnyLargePanelOpen)
    {
        return;
    }

    var world = inGame.CurrentWorldInstance;
    var draw = ImGui.GetBackgroundDrawList();

    foreach (var entity in inGame.CurrentAreaInstance.AwakeEntities.Values)
    {
        if (!entity.IsValid || entity.EntityType != EntityTypes.Monster)
        {
            continue;
        }

        // Only entities actively following a path expose a route.
        if (!entity.TryGetComponent<Pathfinding>(out var pf) || !pf.IsMoving)
        {
            continue;
        }

        var path = pf.PathWorldPositions;
        if (path.Length == 0 || !entity.TryGetComponent<Render>(out var render))
        {
            continue;
        }

        var height = render.WorldPosition.Z;
        if (!world.TryWorldToScreen(render.WorldPosition, height, out var from) ||
            !world.TryWorldToScreen(path[0], height, out var destination)) // index 0 = destination
        {
            continue; // behind the camera
        }

        draw.AddLine(from, destination, ImGuiHelper.Color(255, 60, 40, 230), 2f);
        draw.AddCircleFilled(destination, 5f, ImGuiHelper.Color(255, 60, 40, 230));

        // Optional: the entity's instantaneous heading, independent of the path.
        var dir = pf.MoveDirection; // unit vector, (0,0) when idle
    }
}
```

## Keep visual overlays visible while settings are focused

Use `FocusHelper.IsGameOrOverlayForeground()` for visual overlays that users may tune live from OriathHub settings. This keeps the overlay visible when the game is behind the settings window. Use `FocusHelper.IsGameForeground()` instead for hotkeys, automation logic, and settings that must only consider the game window. The host already applies its own *Hide when game is in background* setting; add this check only if your plugin should always hide.

```csharp
public override void DrawUI()
{
    if (!FocusHelper.IsGameOrOverlayForeground())
    {
        return;
    }

    if (Core.States.GameCurrentState != GameStateTypes.InGameState)
    {
        return;
    }

    var draw = ImGui.GetBackgroundDrawList();
    draw.AddCircleFilled(new Vector2(200, 200), settings.MarkerRadius, ImGuiHelper.Color(0, 255, 0, 180));
}
```

## React to area changes

Coroutines run on the render thread, so avoid blocking work inside them. `StartCoroutine` lets the host cancel the coroutine when the plugin is disabled or reloaded; cancelling it yourself in `OnDisable` is optional.

```csharp
using Coroutine;
using OriathHub.CoroutineEvents;
using System.Collections.Generic;

private readonly HashSet<uint> seenEntities = new();
private ActiveCoroutine? areaCoroutine;

public override void OnEnable(bool isGameOpened)
{
    areaCoroutine = StartCoroutine(OnAreaChanged(), "MyPlugin.AreaChanged");
}

public override void OnDisable()
{
    areaCoroutine?.Cancel();
    areaCoroutine = null;
    seenEntities.Clear();
}

private IEnumerator<Wait> OnAreaChanged()
{
    while (true)
    {
        yield return new Wait(RemoteEvents.AreaChanged);
        // If the plugin is enabled after the current area has already loaded,
        // this event will not fire once just for plugin startup.
        seenEntities.Clear();
        Log.Info("cleared area cache", Name);
    }
}
```

## Read preloaded area files

Use `HybridEvents.PreloadsUpdated` when you need `Core.CurrentAreaLoadedFiles` to be current for the new area.

```csharp
using Coroutine;
using OriathHub.CoroutineEvents;
using System;
using System.Linq;

private ActiveCoroutine? preloadsCoroutine;
private bool hasBreachPreload;

public override void OnEnable(bool isGameOpened)
{
    preloadsCoroutine = StartCoroutine(OnPreloadsUpdated(), "MyPlugin.Preloads");
}

public override void OnDisable()
{
    preloadsCoroutine?.Cancel();
    preloadsCoroutine = null;
}

private IEnumerator<Wait> OnPreloadsUpdated()
{
    while (true)
    {
        yield return new Wait(HybridEvents.PreloadsUpdated);

        hasBreachPreload = Core.CurrentAreaLoadedFiles.PathNames.Keys
            .Any(path => path.Contains("Breach", StringComparison.OrdinalIgnoreCase));
    }
}
```

## Add a foreground hotkey

Global hotkeys are useful for plugin toggles. `HotkeyHelper` does not check focus, so check it yourself. Avoid sending keys unless your plugin is explicitly an automation plugin.

```csharp
using ClickableTransparentOverlay.Win32;
using OriathHub.Utils;

private bool f5WasDown;

public override void DrawUI()
{
    if (FocusHelper.IsGameForeground() && HotkeyHelper.IsPressedOnce(VK.F5, ref f5WasDown))
    {
        settings.ShowWindow = !settings.ShowWindow;
    }

    if (!settings.ShowWindow)
    {
        return;
    }

    // draw your UI
}
```

## Load and free a texture

Put image files under your plugin folder, for example `Plugins/MyPlugin/textures/icon.png`, and load them through the overlay.

```csharp
private string IconPath => Path.Combine(DllDirectory, "textures", "icon.png");
private IntPtr icon;
private uint iconWidth;
private uint iconHeight;

public override void OnEnable(bool isGameOpened)
{
    Core.Overlay.AddOrGetImagePointer(IconPath, false, out icon, out iconWidth, out iconHeight);
}

public override void OnDisable()
{
    Core.Overlay.RemoveImage(IconPath);
    icon = IntPtr.Zero;
}

public override void DrawUI()
{
    if (icon == IntPtr.Zero)
    {
        return;
    }

    if (ImGui.Begin("Icon"))
    {
        ImGui.Image(icon, new Vector2(iconWidth, iconHeight));
    }

    ImGui.End();
}
```

## Provide a custom component

When the host does not wrap a game component your plugin needs, ship your own wrapper: a `ComponentBase` subclass whose **type name matches the game's component name**, with a `public (IntPtr)` constructor. The host discovers it by reflection when your plugin loads, so any entity can hand it back to you.

The names and offsets below are placeholders. Rename `ExampleComponent` to a name from the target entity's
`ComponentNames` collection (or the host entity inspector), then replace `ExampleLayout` with the real
memory layout you reverse-engineer. `ComponentRegistry.RegisteredNames` only lists names that already have
a managed wrapper; it does not list every component present on an entity.

```csharp
using OriathHub.RemoteObjects.Components;
using System.Runtime.InteropServices;

// Your own offsets struct for the component's memory layout (offset is an example).
[StructLayout(LayoutKind.Explicit, Pack = 1)]
public struct ExampleLayout
{
    [FieldOffset(0x30)] public int Value;
}

// Type name "ExampleComponent" must match the game's component name.
public sealed class ExampleComponent : ComponentBase
{
    public ExampleComponent(IntPtr address) : base(address) { }

    public int Value { get; private set; }

    protected override void UpdateData(bool hasAddressChanged)
    {
        if (Core.Process.ReadMemory<ExampleLayout>(this.Address, out var data))
        {
            Value = data.Value;
        }
    }
}
```

Read it from any entity. The generic overload needs no host change and resolves the same wrapper across plugins:

```csharp
if (item.TryGetComponent<ExampleComponent>(out var example))
{
    ImGui.Text($"Value: {example.Value}");
}
```

When the component name is only known at runtime — or you want a component another plugin defined — use the name-based overload, or query `ComponentRegistry` directly:

```csharp
if (entity.TryGetComponent("ExampleComponent", out var comp))
{
    // comp is ComponentBase; cast to ExampleComponent if your plugin references that type.
}

foreach (var name in ComponentRegistry.RegisteredNames)
{
    // every component name that currently has a managed wrapper
}

foreach (var name in entity.ComponentNames)
{
    // every component actually present on this entity, including unsupported ones
}
```

Names already taken by the host (or an earlier plugin) win — you cannot replace a host `Life` with your own; the collision is logged and the host keeps its type. Your registrations are dropped automatically when the plugin is reloaded from disk, so the wrapper type does not pin the old assembly in memory.

## Read raw memory for unsupported data

Prefer host wrappers first. When a wrapper does not expose the field you need, read through `Core.Process` and keep failure paths cheap.

```csharp
using GameOffsets.Natives;
using System.Runtime.InteropServices;

[StructLayout(LayoutKind.Explicit, Pack = 1)]
private struct CustomData
{
    [FieldOffset(0x10)] public StdVector Values;
    [FieldOffset(0x28)] public StdWString Name;
}

private static void TryReadCustomData(IntPtr address)
{
    if (!Core.Process.ReadMemory<CustomData>(address, out var raw))
    {
        return;
    }

    var values = Core.Process.ReadStdVector<int>(raw.Values);
    var name = Core.Process.ReadStdWString(raw.Name);

    Log.Info($"{name}: {values.Length} values", "MyPlugin");
}
```

Use `ReadMemoryRequired<T>` only for one-shot startup reads where failure means the offset is wrong. Do not use required reads in `DrawUI`, entity loops, or parallel code.

## Refresh a custom remote object before drawing

If the host does not track a memory object your plugin needs, derive from `RemoteObjectBase` and refresh it from `OriathEvents.PerFrameDataUpdate`. Pass `forceUpdate: true` so assigning the same address again still re-reads the data.

```csharp
using Coroutine;
using OriathHub.CoroutineEvents;
using OriathHub.RemoteObjects;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

[StructLayout(LayoutKind.Explicit, Pack = 1)]
private struct CustomTrackedStruct
{
    [FieldOffset(0x18)] public int Value;
}

private sealed class CustomTrackedObject : RemoteObjectBase
{
    public CustomTrackedObject(IntPtr address)
        : base(IntPtr.Zero, forceUpdate: true, skipFirstUpdate: true)
    {
        Address = address;
    }

    public int Value { get; private set; }

    protected override void UpdateData(bool hasAddressChanged)
    {
        if (Core.Process.ReadMemory<CustomTrackedStruct>(Address, out var raw))
        {
            Value = raw.Value;
        }
    }

    protected override void CleanUpData()
    {
        Value = 0;
    }
}

private ActiveCoroutine? refreshCoroutine;
private CustomTrackedObject? tracked;

public override void OnEnable(bool isGameOpened)
{
    tracked = new CustomTrackedObject(IntPtr.Zero);
    refreshCoroutine = StartCoroutine(RefreshCustomData(), "MyPlugin.CustomData");
}

public override void OnDisable()
{
    refreshCoroutine?.Cancel();
    refreshCoroutine = null;
    tracked = null;
}

private IEnumerator<Wait> RefreshCustomData()
{
    while (true)
    {
        yield return new Wait(OriathEvents.PerFrameDataUpdate);
        tracked!.Address = FindCurrentCustomAddress();
    }
}
```

## Copy plugin assets and dependencies

The loader finds `Plugins/<FolderName>/<FolderName>*.dll` next to the running `OriathHub.exe`. If your plugin has assets or non-SDK dependencies, copy them beside your plugin DLL. This reuses the `OriathHubDir` property from [getting-started](getting-started.md) — set it to your install folder.

```xml
<Target Name="CopyToHostPluginsDir" AfterTargets="Build" Condition="Exists('$(OriathHubDir)')">
  <ItemGroup>
    <PluginFiles Include="$(OutDir)$(TargetName)$(TargetExt)" />
    <PluginFiles Include="$(OutDir)MyExtraDependency.dll" />
    <PluginFiles Include="textures\icon.png" />
  </ItemGroup>
  <Copy SourceFiles="@(PluginFiles)"
        DestinationFolder="$(OriathHubDir)\Plugins\$(AssemblyName)"
        SkipUnchangedFiles="true" />
</Target>
```

If you add a NuGet dependency that is not already part of OriathHub, set `<EnableDynamicLoading>true</EnableDynamicLoading>` in your plugin project so runtime assemblies are copied to your output, then include those DLLs in the copy target.

## Discover entities already present, then track new ones

`EntitiesAddedThisFrame` is a per-frame delta — it never includes entities that were already awake before your plugin started observing (the spawn bubble at zone-in, or anything already present when the plugin is enabled or reloaded mid-area). Seed the initial set once from `GetAwakeEntitiesSnapshot()`, then keep up with the delta. The dictionary key dedups entities the snapshot and the delta both surface.

```csharp
using Coroutine;
using OriathHub.CoroutineEvents;
using OriathHub.RemoteEnums.Entity;
using OriathHub.RemoteObjects.States.InGameStateObjects; // Entity
using System.Collections.Generic;

private readonly Dictionary<uint, Entity> tracked = new();
private ActiveCoroutine? deltaCoroutine;
private ActiveCoroutine? areaCoroutine;

public override void OnEnable(bool isGameOpened)
{
    SeedFromSnapshot(); // catch entities already present in the current area
    deltaCoroutine = StartCoroutine(TrackDelta(), "MyPlugin.TrackDelta");
    areaCoroutine = StartCoroutine(OnAreaChanged(), "MyPlugin.AreaChanged");
}

public override void OnDisable()
{
    deltaCoroutine?.Cancel();
    areaCoroutine?.Cancel();
    deltaCoroutine = areaCoroutine = null;
    tracked.Clear();
}

private void SeedFromSnapshot()
{
    if (Core.States.GameCurrentState != GameStateTypes.InGameState) return;
    foreach (var entity in Core.States.InGameStateObject.CurrentAreaInstance.GetAwakeEntitiesSnapshot())
        Consider(entity);
}

private IEnumerator<Wait> OnAreaChanged()
{
    while (true)
    {
        yield return new Wait(RemoteEvents.AreaChanged);
        tracked.Clear();
        SeedFromSnapshot(); // entities already present at zone-in
    }
}

private IEnumerator<Wait> TrackDelta()
{
    while (true)
    {
        yield return new Wait(OriathEvents.PerFrameDataUpdate);
        if (Core.States.GameCurrentState != GameStateTypes.InGameState) continue;
        foreach (var entity in Core.States.InGameStateObject.CurrentAreaInstance.EntitiesAddedThisFrame)
            Consider(entity); // later arrivals
    }
}

private void Consider(Entity entity)
{
    if (entity.EntityType == EntityTypes.Monster && !tracked.ContainsKey(entity.Id))
        tracked[entity.Id] = entity;
}
```

## Read atlas map nodes (biomes, content and player hideouts)

`GameUi.AtlasMapsNodesUiElements` is empty unless your plugin holds a lease (the host skips the per-frame node enumeration otherwise). Request it in `OnEnable`, dispose it in `OnDisable`, then read each node's name, biome, and rolled content. Biome names come from `EndgameMapBiomes`, indexed by `EndgameMapBiomeId`; the content names are already resolved on the node. Player hideout owner, modifier and reward, and the unit a recruitment outpost offers (`node.RecruitableUnit`), are resolved on the node too. See [UI panels](api-overview.md#ui-panels) for every node member.

```csharp
using OriathHub.RemoteObjects.FilesStructures;          // EndgameMapBiomes
using OriathHub.RemoteObjects.States.InGameStateObjects; // ImportantUiElements
using System;
using System.Numerics;

private IDisposable? atlasLease;

public override void OnEnable(bool isGameOpened)
{
    this.atlasLease = ImportantUiElements.RequestAtlasMapNodes();
}

public override void OnDisable()
{
    this.atlasLease?.Dispose();
    this.atlasLease = null;
}

public override void DrawUI()
{
    if (Core.States.GameCurrentState != GameStateTypes.InGameState) return;

    var gameUi = Core.States.InGameStateObject.GameUi;
    if (!gameUi.IsAtlasMapOpen) return;

    EndgameMapBiomes.TryGetNames(out var biomeNames);
    var draw = ImGui.GetForegroundDrawList();

    foreach (var node in gameUi.AtlasMapsNodesUiElements)
    {
        if (!node.IsVisible || node.IsCompleted) continue;

        var biome = node.EndgameMapBiomeId < biomeNames.Count
            ? biomeNames[node.EndgameMapBiomeId]
            : "?";
        var content = node.Content.Count > 0 ? string.Join(", ", node.Content) : "—";

        draw.AddText(node.Position, 0xFFFFFFFF, $"{node.MapName} [{biome}] {content}");

        // A player hideout, or one of the 3 to 5 maps it modifies.
        if (node.IsPlayerHideout || node.PlayerHideoutReward.Length > 0)
        {
            var owner = node.IsPlayerHideout ? $"{node.PlayerHideoutOwner}'s Hideout | " : string.Empty;
            draw.AddText(node.Position + new Vector2(0, 16), 0xFF73E68C,
                $"{owner}{node.PlayerHideoutModifier} | Reward: {node.PlayerHideoutReward}");
        }
    }
}
```

## Resolve item names from `.dat` tables

When the host wrapper does not give you a readable name, resolve it from a loaded data file. `BaseItemTypes` maps an entity/item metadata path to its localized base name and class; the table is read from game memory once and cached for the session.

```csharp
using OriathHub.RemoteObjects.FilesStructures; // BaseItemTypes

private void LogItemName(Entity item)
{
    if (BaseItemTypes.TryGet(item.Path, out var baseType))
        Log.Info($"{baseType.Name} ({baseType.ClassName})", Name);
}
```

For a table the host does not wrap with a convenience reader, resolve the row block yourself with `DatFileReader.TryGetDatTable(path, out var table)` and read each row using a row size and column offsets you define in your plugin (the SDK's `GameOffsets` ships only `Natives`, no table layouts — expect to update them when the game patches). See [API reference → Reading `.dat`/`.datc64` tables by name](api-overview.md#reading-datdatc64-tables-by-name).
