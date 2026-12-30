# Examples

Short code for common tasks. Copy what you need into your plugin class. The complete [samples](../samples) show the same things in a plugin that you can build.

- **Basics:** [Save settings](#save-settings) · [Show live values](#show-live-values) · [React to a key](#react-to-a-key) · [Do something in every new area](#do-something-in-every-new-area)
- **In the game world:** [Draw over monsters](#draw-over-monsters) · [Follow new entities](#follow-new-entities) · [Draw where monsters walk](#draw-where-monsters-walk) · [Show a buff](#show-a-buff)
- **Windows and items:** [Read the maps of the atlas](#read-the-maps-of-the-atlas) · [Find the name of an item](#find-the-name-of-an-item)
- **Files:** [Show a picture](#show-a-picture) · [Get something from the internet](#get-something-from-the-internet) · [See what an area loaded](#see-what-an-area-loaded)
- **Data the SDK does not have:** [Read a component](#read-a-component-the-sdk-does-not-have) · [Read raw memory](#read-raw-memory)

All of them use these lines at the top of the file. An example that needs more has them in its code.

```csharp
using ImGuiNET;
using OriathHub;
using OriathHub.Plugin;
using OriathHub.RemoteEnums;
using OriathHub.RemoteEnums.Entity;
using OriathHub.RemoteObjects.Components;
using OriathHub.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
```

## Save settings

```csharp
public sealed class MySettings
{
    public bool ShowText = true;
    public Vector4 TextColor = new(1f, 1f, 1f, 1f);
}

private MySettings settings = new();

public override void OnEnable(bool isGameOpened) => settings = LoadSettings<MySettings>();

public override void SaveSettings() => SaveSettings(settings);

public override IEnumerable<PluginSetting> GetSettings()
{
    yield return new SwitchSetting("Text", "Show text", settings.ShowText, on => settings.ShowText = on);

    // A setting that has no effect now is left out
    if (settings.ShowText)
        yield return new ColorSetting("Text", "Text color", settings.TextColor, color => settings.TextColor = color);
}
```

[Avalonia components](avalonia-components.md) has every kind of setting, with pictures.

## Show live values

Put them on the **Dashboard** of your plugin, in the OriathHub window. Read the game in `DrawUI`, keep the values, and only show them in `DrawDashboard`:

```csharp
private int areaLevel;
private (int Now, int Full)? life;

public override void DrawUI()
{
    life = null;
    if (Core.States.GameCurrentState != GameStateTypes.InGameState)
        return;   // most data is only there while the player is in an area

    var area = Core.States.InGameStateObject.CurrentAreaInstance;
    areaLevel = area.CurrentAreaLevel;
    if (area.Player.TryGetComponent<Life>(out var component))
        life = (component.Health.Current, component.Health.Total);
}

public override IEnumerable<PluginSetting> DrawDashboard()
{
    if (life is not { } now)
    {
        yield return new NoteSetting("Now", "Not in an area") { Hint = "Enter an area to see your life here." };
        yield break;
    }

    yield return new FactsSetting("Now", "Values", new Fact("Area level", $"{areaLevel}"), new Fact("Life", $"{now.Now} of {now.Full}"));
    yield return new ButtonSetting("Now", "Write to the log", "Write", () => Log.Info($"Life: {now.Now}", Name));
}
```

OriathHub asks for the list several times a second, so the values stay up to date by themselves. There are also [bars, tables and more](avalonia-components.md#all-components).

Does the player need the value while playing? Then draw a short text over the game, as in the next example. Do not open an ImGui window for it.

## React to a key

```csharp
using ClickableTransparentOverlay.Win32;

private bool show = true;
private bool keyWasDown;

public override void DrawUI()
{
    // Without the first check, the key also works while the user types in another program
    if (FocusHelper.IsGameForeground() && HotkeyHelper.IsPressedOnce(VK.F5, ref keyWasDown))
        show = !show;

    if (!show)
        return;

    ImGui.GetBackgroundDrawList().AddText(new Vector2(20, 20), 0xFFFFFFFF, "Press F5 to hide this");
}
```

To let the user choose the key, keep a `VK` in your settings, and add a `KeySetting`.

## Do something in every new area

```csharp
using Coroutine;
using OriathHub.CoroutineEvents;

private int areas;

public override void OnEnable(bool isGameOpened) => StartCoroutine(CountAreas(), "MyPlugin.CountAreas");

private IEnumerator<Wait> CountAreas()
{
    while (true)
    {
        yield return new Wait(RemoteEvents.AreaChanged);
        areas++;
        Log.Info($"Area {areas} since the plugin was turned on", Name);
    }
}
```

The coroutine ends by itself when the plugin is turned off. The event does not come for the area the player is already in at the start.

## Draw over monsters

```csharp
public override void DrawUI()
{
    if (Core.States.GameCurrentState != GameStateTypes.InGameState)
        return;

    var game = Core.States.InGameStateObject;
    if (game.GameUi.IsAnyLargePanelOpen)
        return;   // do not draw over the stash, the atlas and so on

    foreach (var (_, entity) in game.CurrentAreaInstance.AwakeEntities)
    {
        // What costs nothing first. Every TryGetComponent reads the memory of the game
        if (!entity.IsValid || entity.EntityType != EntityTypes.Monster || entity.EntityState == EntityStates.Useless)
            continue;

        if (entity.TryGetComponent<ObjectMagicProperties>(out var properties) && properties.Rarity == Rarity.Rare &&
            entity.TryGetComponent<Render>(out var render) &&
            game.CurrentWorldInstance.TryWorldToScreen(render.WorldPosition, out var screen))   // false: behind the camera
        {
            ImGui.GetBackgroundDrawList().AddText(screen, ImGuiHelper.Color(255, 220, 80, 255), "Rare");
        }
    }
}
```

`GetForegroundDrawList()` draws on top of what everything else drew in `GetBackgroundDrawList()`. For the large map, see [Draw on the large map](api/ui-panels.md#draw-on-the-large-map-and-the-minimap).

## Follow new entities

`EntitiesAddedThisFrame` only has what is new in this frame. So first take everything that is already there, once at the start and once in every new area.

```csharp
using Coroutine;
using OriathHub.CoroutineEvents;
using OriathHub.RemoteObjects.States.InGameStateObjects;

private readonly Dictionary<uint, Entity> chests = [];

public override void OnEnable(bool isGameOpened)
{
    AddAll();
    StartCoroutine(AddNew(), "MyPlugin.AddNew");
    StartCoroutine(StartOver(), "MyPlugin.StartOver");
}

public override void OnDisable() => chests.Clear();

private IEnumerator<Wait> StartOver()
{
    while (true)
    {
        yield return new Wait(RemoteEvents.AreaChanged);
        chests.Clear();
        AddAll();
    }
}

private IEnumerator<Wait> AddNew()
{
    while (true)
    {
        yield return new Wait(OriathEvents.PostPerFrameDataUpdate);
        if (Core.States.GameCurrentState == GameStateTypes.InGameState)
            Add(Core.States.InGameStateObject.CurrentAreaInstance.EntitiesAddedThisFrame);
    }
}

private void AddAll()
{
    if (Core.States.GameCurrentState == GameStateTypes.InGameState)
        Add(Core.States.InGameStateObject.CurrentAreaInstance.GetAwakeEntitiesSnapshot());
}

private void Add(IEnumerable<Entity> entities)
{
    foreach (var entity in entities.Where(entity => entity.EntityType == EntityTypes.Chest))
        chests[entity.Id] = entity;
}
```

## Draw where monsters walk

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

## Show a buff

```csharp
private (string Name, float TimeLeft)[] buffs = [];

public override void DrawUI()
{
    buffs = Core.States.GameCurrentState == GameStateTypes.InGameState &&
        Core.States.InGameStateObject.CurrentAreaInstance.Player.TryGetComponent<Buffs>(out var component)
            ? component.StatusEffects.Select(effect => (effect.Key, effect.Value.TimeLeft)).ToArray()
            : [];
}

public override IEnumerable<PluginSetting> DrawDashboard()
{
    yield return new ListSetting(
        "Buffs",
        "Buffs",
        [new ListColumn("Name"), new ListColumn("Seconds left", 140) { Right = true }],
        buffs.Select(buff => new ListCell[] { buff.Name, $"{buff.TimeLeft:0.0}" }));
}
```

The **Dashboard** now shows the names that you need to check for one buff, for example with `component.StatusEffects.ContainsKey("...")`.

## Read the maps of the atlas

`GameUi.AtlasMapsNodesUiElements` is empty unless your plugin holds a [lease](gotchas.md#some-data-requires-an-opt-in-lease). With one, you can read the name, biome and content of every map. Biome names come from `EndgameMapBiomes`, indexed by `EndgameMapBiomeId`; the content names are already resolved on the node. Player hideout owner, modifier and reward, and the unit a recruitment outpost offers (`node.RecruitableUnit`), are resolved on the node too. See [UI panels](api/ui-panels.md#all-panels) for every node member.

```csharp
using OriathHub.RemoteObjects.FilesStructures;          // EndgameMapBiomes
using OriathHub.RemoteObjects.States.InGameStateObjects; // ImportantUiElements

public override void OnEnable(bool isGameOpened) => TrackDisposable(ImportantUiElements.RequestAtlasMapNodes());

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

## Find the name of an item

When the host wrapper does not give you a readable name, resolve it from a loaded data file. `BaseItemTypes` maps an entity/item metadata path to its localized base name and class; the table is read from game memory once and cached for the session.

```csharp
using OriathHub.RemoteObjects.FilesStructures;           // BaseItemTypes
using OriathHub.RemoteObjects.States.InGameStateObjects; // Entity

private void LogItemName(Entity item)
{
    if (BaseItemTypes.TryGet(item.Path, out var baseType))
        Log.Info($"{baseType.Name} ({baseType.ClassName})", Name);
}
```

For a table the host does not wrap with a convenience reader, resolve the row block yourself with `DatFileReader.TryGetDatTable(path, out var table)` and read each row using a row size and column offsets you define in your plugin (the SDK's `GameOffsets` ships only `Natives`, no table layouts — expect to update them when the game patches). See [Reading `.dat` tables](api/raw-memory.md#reading-datdatc64-tables-by-name).

## Show a picture

The file is in the folder of your plugin. [Getting started](getting-started.md#add-files-or-other-libraries) shows how the build copies it there.

```csharp
private string IconPath => Path.Combine(DllDirectory, "textures", "icon.png");

public override void DrawUI()
{
    // Reads the file the first time, and gives you the same texture after that
    Core.Overlay.AddOrGetImagePointer(IconPath, false, out var icon, out var width, out var height);
    ImGui.GetBackgroundDrawList().AddImage(icon, new Vector2(20, 20), new Vector2(20 + width, 20 + height));
}

public override void OnDisable() => Core.Overlay.RemoveImage(IconPath);
```

## Get something from the internet

Your code runs on the thread that draws, so waiting in it stops the whole overlay. Start a `Task`, and only look at its result.

```csharp
using System.Net.Http;
using System.Threading.Tasks;

private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };
private Task<string>? news;

public override void OnEnable(bool isGameOpened) => news = http.GetStringAsync("https://example.com/news.txt");

public override IEnumerable<PluginSetting> DrawDashboard()
{
    var text = news switch
    {
        { IsCompletedSuccessfully: true } => news.Result,
        { IsFaulted: true } => $"Failed: {news.Exception?.InnerException?.Message}",
        _ => "Loading...",
    };

    yield return new NoteSetting("News", "News") { Hint = text };
}

public override void OnDisable() => http.CancelPendingRequests();
```

For item prices you do not need this: use the shared ones in [`Core.Prices`](api/items-and-prices.md#shared-item-prices).

## See what an area loaded

The files that the game loads for an area tell what is in it. `PreloadsUpdated` comes when the list is ready, a little after `AreaChanged`.

```csharp
using Coroutine;
using OriathHub.CoroutineEvents;

private bool hasBreach;

public override void OnEnable(bool isGameOpened) => StartCoroutine(CheckFiles(), "MyPlugin.CheckFiles");

private IEnumerator<Wait> CheckFiles()
{
    while (true)
    {
        yield return new Wait(HybridEvents.PreloadsUpdated);
        hasBreach = Core.CurrentAreaLoadedFiles.PathNames.Keys.Any(path => path.Contains("Breach", StringComparison.OrdinalIgnoreCase));
    }
}
```

## Read a component the SDK does not have

Write a class that derives from `ComponentBase`. Its **name has to be the name that the game uses**, and its constructor takes only the address. OriathHub finds it when it loads your plugin. The names are in `entity.ComponentNames` and in [Memory Lab](memory-lab.md).

```csharp
using System.Runtime.InteropServices;

public sealed class WorldItem : ComponentBase
{
    public WorldItem(IntPtr address) : base(address) { }

    public IntPtr Owner { get; private set; }

    protected override void UpdateData(bool hasAddressChanged)
    {
        base.UpdateData(hasAddressChanged);
        if (Core.Process.ReadMemory<Layout>(Address, out var data))   // false: could not be read, so keep the old value
            Owner = data.Owner;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    private struct Layout
    {
        [FieldOffset(0x08)] public IntPtr Owner;   // add the fields you found here
    }
}
```

Use it like any other component:

```csharp
private static bool IsItemOnGround(OriathHub.RemoteObjects.States.InGameStateObjects.Entity entity) =>
    entity.TryGetComponent<WorldItem>(out var item) && item.Owner == entity.Address;
```

The sample [SampleCustomMemory](../samples/SampleCustomMemory) is a whole plugin with one. More about this is in [Components](api/components.md#plugin-provided-components-and-the-registry).

## Read raw memory

When the SDK has no class for something, describe the fields you need, and read them through `Core.Process`. The offsets here are made up: find yours with [Memory Lab](memory-lab.md#when-the-sdk-does-not-have-it), and check them after every game patch.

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

For an object that you read in every frame, see [Custom remote objects](api/raw-memory.md#custom-remote-objects).
