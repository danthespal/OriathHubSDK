# Components

What an entity is made of: its life, position, rarity, buffs and more. Part of the [API reference](../api-overview.md).

**On this page:** [Reading a component](#reading-a-component) · [`Life`](#life) · [`Actor`](#actor) · [`Buffs`](#buffs) · [`Render`](#render) · [`Pathfinding`](#pathfinding) · [`Positioned`](#positioned) · [`ObjectMagicProperties`](#objectmagicproperties) · [`Mods`](#mods) · [`Stats`](#stats) · [`Player`](#player) · [`Chest`](#chest) · [`Shrine`](#shrine) · [`MinimapIcon`](#minimapicon) · [`Targetable`](#targetable) · [`Transitionable`](#transitionable) · [`TriggerableBlockage`](#triggerableblockage) · [`Charges`](#charges) · [`Stack`](#stack) · [`Quality`](#quality) · [`SkillGem`](#skillgem) · [`RenderItem`](#renderitem) · [`Sockets`](#sockets) · [`Animated`](#animated) · [`StateMachine`](#statemachine) · [`NPC` / `DiesAfterTime`](#npc--diesaftertime)

## Reading a component

Retrieve any component with `TryGetComponent<T>`. Components live in `OriathHub.RemoteObjects.Components`. The entity caches the component object. While `IsValid` is `true`, **each call refreshes a cached component from game memory**, including repeated calls in the same frame; the string-name overload behaves the same way. Call it once per component, entity and frame, and pass the result around instead of asking again. The component object is shared and can be updated by another caller; copy the values you need if you want to keep a snapshot.

- When the entity is no longer valid (`IsValid` is `false`), an already-cached component is returned with its last known values instead of being refreshed. This does not make the entity live again; check `IsValid` before drawing moving entities. Setting the entity's address to zero clears its component cache and marks it invalid.
- A successful `TryGetComponent` means a wrapper exists, not that every memory read succeeded. Components can expose defaults or previous values after a failed read; handle missing or incomplete data and retry on a later update.
- Collections on `Actor`, `Buffs` and `Stats` are replaced with new instances on each update rather than cleared and refilled, so a reference you hold or are enumerating stays a consistent snapshot. `Mods` and `ObjectMagicProperties` refill the same lists, but only when the component's address changes.

```csharp
using OriathHub.RemoteObjects.Components;

if (entity.TryGetComponent<Life>(out var life))
{
    // The Life wrapper exists; use its current values.
}
```

All component classes inherit from `ComponentBase`, which exposes the remote `Address` inherited from `RemoteObjectBase`.

| Member | Type | Description |
|---|---|---|
| `Address` | `IntPtr` | Remote address of the component wrapper's backing memory. |
| `IsParentValid(parentEntityAddress)` | `bool` | Returns `true` if the component still belongs to the supplied entity address. Mostly useful for defensive raw-memory reads; `TryGetComponent<T>` handles normal plugin use. |

```csharp
if (entity.TryGetComponent<Life>(out var life) && !life.IsParentValid(entity.Address))
    return; // stale component from a torn frame; skip this entity
```

### Plugin-provided components and the registry

A component wrapper is just a `ComponentBase` subclass whose **type name matches the game's component name**. You can ship your own for a component the host does not model — give it a `public (IntPtr)` constructor and override `UpdateData`:

```csharp
using OriathHub.RemoteObjects.Components;

// Rename "ExampleComponent" to the real component name as the game reports it (visible in the
// entity inspector), and read your own offsets struct for its layout.
public sealed class ExampleComponent : ComponentBase
{
    public ExampleComponent(IntPtr address) : base(address) { }
    public int Value { get; private set; }

    protected override void UpdateData(bool hasAddressChanged)
    {
        if (Core.Process.ReadMemory<ExampleLayout>(this.Address, out var data))
            this.Value = data.Value;
    }
}

// Read it from any entity — the generic overload works across plugins with no host change:
if (entity.TryGetComponent<ExampleComponent>(out var c)) { /* c.Value */ }
```

See [the example](../examples.md#read-a-component-the-sdk-does-not-have) for a version with a struct of its own.

When a plugin loads, the host reflects over its assembly and registers every such type in **`ComponentRegistry`**, a `name -> Type` map seeded with the host components. This lets a component be resolved by name when the concrete type is not known at compile time — for the entity inspector, or for one plugin to reach a component another plugin defined.

| Member | Description |
|---|---|
| `ComponentRegistry.TryResolve(name, out Type)` | Resolve a component name to its registered wrapper type. |
| `ComponentRegistry.TryCreate(name, address, out ComponentBase)` | Raw factory: resolve and construct a wrapper at an address (does not consult an entity's component list). |
| `ComponentRegistry.RegisteredNames` | Names that currently have a managed wrapper registered by the host or a plugin. This is not an entity's component list. |
| `entity.TryGetComponent(string name, out ComponentBase, shouldCache = true)` | Entity-scoped, name-based component access (the string counterpart of `TryGetComponent<T>`). |
| `entity.ComponentNames` | Names actually present on this entity, including unsupported components. Use this for discovery. |

```csharp
// Resolve and inspect a component by name (e.g. supplied at runtime):
if (entity.TryGetComponent("ExampleComponent", out var comp))
{
    // comp is ComponentBase; cast to the concrete type if you reference it, or read raw memory
}
```

Names already registered by the host (or an earlier plugin) win — a plugin cannot shadow a host component; the collision is logged and ignored. Registrations are dropped when a plugin is reloaded from disk, so the wrapper type does not pin the old assembly in memory.

## `Life`

Vitals for any living entity — monsters, players, some NPCs.

| Member | Type | Description |
|---|---|---|
| `IsAlive` | `bool` | `true` if current health > 0. |
| `Health` | `VitalInfo` | Health resource. |
| `Mana` | `VitalInfo` | Mana resource. |
| `EnergyShield` | `VitalInfo` | Energy shield resource. |
| `Ward` | `VitalInfo` | Ward resource. |

**`VitalInfo` properties:**

| Member | Type | Description |
|---|---|---|
| `Current` | `int` | Current amount. |
| `Total` | `int` | Maximum amount. |
| `PtrToLifeComponent` | `IntPtr` | Pointer to the underlying Life component vital block. Mostly useful for raw-memory diagnostics. |
| `Unreserved` | `int` | Maximum minus reserved. |
| `ReservedFlat` | `int` | Flat-reserved amount (e.g. from aura skills). |
| `ReservedPercent` | `int` | Percent reservation × 100 (2023 → 20.23 %). |
| `ReservedTotal` | `int` | Calculated total reservation. |
| `Regeneration` | `float` | Regen rate (positive while regenerating). |
| `CurrentInPercent()` | `int` | `Current` as a percentage of `Unreserved`. |
| `ReservedInPercent()` | `int` | `ReservedTotal` as a percentage of `Total`. |

```csharp
if (entity.TryGetComponent<Life>(out var life) && life.IsAlive)
{
    int hpPct = life.Health.CurrentInPercent();   // 0–100
    int maPct = life.Mana.CurrentInPercent();
    int esPct = life.EnergyShield.CurrentInPercent();

    bool lowLife = hpPct < 35;
}
```

## `Actor`

Animation state and active skill data for monsters and players.

| Member | Type | Description |
|---|---|---|
| `AnimationId` | `int` | Current `Animation.dat` row id. This is the stable value to compare in plugins. |
| `AnimationName` | `string` | Current animation name resolved from the game's loaded `Animation.dat`, with enum fallback when unavailable. |
| `ActiveSkills` | `Dictionary<string, ActiveSkillInfo>` | All known active skills, keyed by skill name. |
| `IsSkillUsable` | `HashSet<string>` | Names of skills currently off cooldown and usable. For most use-cases this is all you need; for per-skill cooldown details see `ActiveSkillCooldowns`. |
| `ActiveSkillCooldowns` | `Dictionary<uint, ActiveSkillCooldownInfo>` | Per-skill cooldown records, keyed by the packed skill/equipment id (`ActiveSkillCooldownInfo.SkillKey`). Matches the `UnknownIdAndEquipmentInfo` key in `ActiveSkillInfo`. |
| `DeployedEntities` | `int[256]` | Per-type count of deployed objects (totems, mines, minions …). Index is the deployed-object type ID. |

**`ActiveSkillInfo` properties:**

| Member | Type | Description |
|---|---|---|
| `ActiveSkillsDatId` | `uint` | Row ID in ActiveSkills.dat. |
| `TotalCooldownTimeInMs` | `int` | Cooldown duration in milliseconds. |
| `TotalUses` | `int` | Total number of times the skill has been used this session. |
| `UnknownIdAndEquipmentInfo` | `uint` | Packed gem socket / equipment info. Use as the key into `Actor.ActiveSkillCooldowns`. |
| `ActionTypesDatRow` | `IntPtr` | Pointer to the ActionTypes.dat row; its first field is the skill Id string. |
| `GrantedEffectsPerLevelDatRow` | `IntPtr` | Pointer to the GrantedEffectsPerLevel.dat row. |
| `GrantedEffectStatSetsPerLevelDatRow` | `IntPtr` | Pointer to the GrantedEffectStatSetsPerLevel.dat row. |

**`ActiveSkillCooldownInfo` properties:**

| Member | Type | Description |
|---|---|---|
| `SkillKey` | `uint` | Packed skill/equipment id — matches `ActiveSkillInfo.UnknownIdAndEquipmentInfo`. |
| `ActiveSkillsDatId` | `int` | Row ID in ActiveSkills.dat for this cooldown record. |
| `MaxUses` | `int` | Maximum simultaneous uses before the skill enters cooldown. |
| `TotalCooldownTimeInMs` | `int` | Full cooldown duration in milliseconds. |
| `TotalActiveCooldowns` | `int` | Number of currently active (unexpired) cooldown instances. |
| `CannotBeUsed` | `bool` | `true` when all uses are on cooldown (`TotalActiveCooldowns >= MaxUses`). Equivalent to the logic behind `IsSkillUsable`. |

```csharp
if (entity.TryGetComponent<Actor>(out var actor))
{
    bool isRunning = actor.AnimationName == "Run";
    int animationId = actor.AnimationId;

    if (actor.ActiveSkills.TryGetValue("Ice Strike", out var skill))
        Log.Info($"cooldown: {skill.TotalCooldownTimeInMs} ms", Name);

    bool canUse = actor.IsSkillUsable.Contains("Ice Strike");

    // Per-skill cooldown detail
    if (actor.ActiveSkills.TryGetValue("Ice Strike", out var iceStrike) &&
        actor.ActiveSkillCooldowns.TryGetValue(iceStrike.UnknownIdAndEquipmentInfo, out var cd))
    {
        Log.Info($"active cooldowns: {cd.TotalActiveCooldowns}/{cd.MaxUses}", Name);
    }
}
```

## `Buffs`

Active buffs and debuffs on an entity.

| Member | Type | Description |
|---|---|---|
| `StatusEffects` | `ConcurrentDictionary<string, StatusEffectInfo>` | All active effects, keyed by buff name. |
| `FlaskActive` | `bool[5]` | Whether each flask slot (0–4) is currently active. Only meaningful on the local player entity. |

**`StatusEffectInfo` properties:**

| Member | Type | Description |
|---|---|---|
| `BuffDefinationPtr` | `IntPtr` | Pointer to the buff definition row. The spelling matches the public API. |
| `BuffType` | `byte` | Raw buff type from the buff definition row; `4` is a flask effect. Cached per definition, so free to read. |
| `TotalTime` | `float` | Full duration in seconds (`float.MaxValue` for permanent effects). |
| `TimeLeft` | `float` | Remaining time in seconds. |
| `Charges` | `short` | Stack count. |
| `SourceEntityId` | `uint` | ID of the entity that applied the effect. |
| `FlaskSlot` | `short` | Source flask slot (0–4); -1 if not from a flask. |
| `Effectiveness` | `short` | Raw effectiveness modifier (display value = 100 + this). |

```csharp
if (entity.TryGetComponent<Buffs>(out var buffs))
{
    // Check for a specific debuff
    if (buffs.StatusEffects.TryGetValue("ignited", out var burn))
        Log.Info($"burning, {burn.TimeLeft:0.0}s left", Name);

    // Check the player's flask slots (local player only)
    bool flask1Active = buffs.FlaskActive[0];
    bool flask2Active = buffs.FlaskActive[1];
}
```

## `Render`

World-space and grid-space position.

| Member | Type | Description |
|---|---|---|
| `WorldPosition` | `StdTuple3D<float>` | 3D world position (X, Y, Z). Z points toward the entity's healthbar. Pass directly to `TryWorldToScreen`. |
| `GridPosition` | `StdTuple3D<float>` | 2D grid (map) position derived from world position. Z is always 0. |
| `TerrainHeight` | `float` | Height of the terrain tile the entity stands on. |
| `ModelBounds` | `StdTuple3D<float>` | Model bounding-box extents. |

```csharp
if (entity.TryGetComponent<Render>(out var render))
{
    // Draw text at the entity's screen position
    if (world.TryWorldToScreen(render.WorldPosition, out var screen))
    {
        ImGui.GetBackgroundDrawList().AddText(screen, 0xFFFFFFFF, entity.Path);
    }

    // Grid position — useful for minimap overlays
    float gx = render.GridPosition.X;
    float gy = render.GridPosition.Y;
}
```

## `Pathfinding`

Live navigation state — where an entity is moving and the path it is following. Present on entities that
navigate the area (monsters, minions, the player).

| Member | Type | Description |
|---|---|---|
| `IsMoving` | `bool` | `true` while the entity is actively following a path. |
| `PathWorldPositions` | `Vector2[]` | The computed path as world-space X/Y points, **destination-first**: index `0` is the destination it is heading toward, higher indices trace back toward where it came from (the entity sits near index `1`). Empty when idle. Pass each point to `TryWorldToScreen` (using the entity's world Z as the height) to draw the route. |
| `MoveDirection` | `StdTuple2D<float>` | Normalized 2-D heading (unit vector) the entity is moving toward. Zero-length when idle. |
| `CurrentNodeIndex` | `int` | Current waypoint node index, or `-1` when idle. |
| `TargetNodeIndex` | `int` | Target waypoint node index, or `-1` when idle. |

```csharp
if (entity.TryGetComponent<Pathfinding>(out var pf) && pf.IsMoving &&
    pf.PathWorldPositions.Length > 0 &&
    entity.TryGetComponent<Render>(out var render))
{
    var height = render.WorldPosition.Z;
    if (world.TryWorldToScreen(render.WorldPosition, height, out var from) &&
        world.TryWorldToScreen(pf.PathWorldPositions[0], height, out var destination)) // [0] = destination
    {
        ImGui.GetBackgroundDrawList().AddLine(from, destination, 0xFF00FFFF, 2f);
    }
}
```

The waypoint node indices point into an area-wide navigation graph the SDK does not expose — use
`PathWorldPositions` (already converted to world space) to draw the route, not the raw indices.

## `Positioned`

Faction and alignment.

| Member | Type | Description |
|---|---|---|
| `IsFriendly` | `bool` | `true` if the entity is on the player's side. |
| `Flags` | `byte` | Raw reaction flags byte. |
| `Rotation` | `float` | The entity's facing, in radians. Read from the game on access rather than refreshed for every entity — read it once per frame, not repeatedly. |
| `ExplosionRadiusBonus` | `int` | Extra hit radius, in grid units, of an explosion centred on this entity; `0` for entities the game never blows up. Read on access, like `Rotation`. |
| `TryGetGridPosition(out StdTuple2D<int> grid)` | `bool` | The entity's grid cell in whole units, the position the game measures Expedition ranges against. `false` until the game has placed the entity. Read on call, like `Rotation`. |

```csharp
if (entity.TryGetComponent<Positioned>(out var pos) && !pos.IsFriendly)
{
    // hostile
}
```

## `ObjectMagicProperties`

Rarity and mod data for monsters and chests.

| Member | Type | Description |
|---|---|---|
| `Rarity` | `Rarity` (enum) | `Normal`, `Magic`, `Rare`, `Unique`. |
| `Mods` | `List<(string name, (float value0, float value1) values)>` | All mods with numeric ranges. Value is `float.NaN` if the mod has no numeric value. |
| `ModNames` | `HashSet<string>` | All mod names for fast lookup. |
| `ModStats` | `Dictionary<GameStats, int>` | Stats granted by the entity's mods. |

```csharp
if (entity.TryGetComponent<ObjectMagicProperties>(out var omp))
{
    bool isRare    = omp.Rarity == Rarity.Rare;
    bool isBeyond  = omp.ModNames.Contains("MonsterConvertsOnDeath");
    bool isEnraged = omp.ModNames.Contains("MonsterEnraged");
}
```

## `Mods`

Like `ObjectMagicProperties` but for items (ground drops, inventory items). Mods are only read once when the address first changes, so this is safe to call on every frame.

| Member | Type | Description |
|---|---|---|
| `Rarity` | `Rarity` | `Normal`, `Magic`, `Rare`, `Unique`. |
| `ItemLevel` | `int` | Item level of the owning item (SDK 0.34.0). Mod tiers whose required level is above it cannot roll on the item. |
| `ImplicitMods` | `List<(string, (float, float))>` | Implicit mods. |
| `ExplicitMods` | `List<(string, (float, float))>` | Explicit (rolled) mods. |
| `EnchantMods` | `List<(string, (float, float))>` | Enchantment mods. |
| `HellscapeMods` | `List<(string, (float, float))>` | Hellscape mods. |
| `ModStats` | `Dictionary<GameStats, int>` | Stats granted by the item's mods (same shape as `ObjectMagicProperties.ModStats`). Only populated when the component address first changes (i.e. when the item is first seen). |

```csharp
if (entity.TryGetComponent<Mods>(out var mods))
{
    foreach (var (name, (v0, v1)) in mods.ExplicitMods)
        Log.Info($"{name}: {v0}–{v1}", Name);
}
```

## `Stats`

Numeric stat values, split by source.

| Member | Type | Description |
|---|---|---|
| `StatsChangedByItems` | `Dictionary<GameStats, int>` | Stats from equipped items. |
| `StatsChangedByBuffAndActions` | `Dictionary<GameStats, int>` | Stats from buffs and skills. |
| `TryGetStat(stat, out value)` | `bool` | Gets the value the game uses for a stat, or returns `false` when the entity does not have it. Added in SDK 0.44.0. |
| `CurrentWeaponIndex` | `int` | Active weapon set (0 = weapon I, 1 = weapon II). |
| `IsInShapeshiftedForm` | `bool` | `true` if the entity is currently in a shapeshifted form. |
| `ShapeshiftFormsDatRow` | `IntPtr` | Pointer to the active `ShapeshiftForms.dat` row, or `IntPtr.Zero` when not shapeshifted. Use this to identify which form is active via a raw read. |

Use `TryGetStat` unless you need to know where a stat comes from. When both dictionaries hold the same stat, the game uses the value in `StatsChangedByItems`, and so does `TryGetStat`.

`Stats` members are public fields (kept for compatibility with compiled plugins) — treat them as read-only; writing to them corrupts what the host and other plugins see. The two dictionaries are replaced with new instances on each update.

`GameStats` is a large enum in `OriathHub.RemoteEnums`. Browse it in your IDE for the full list of stats.

Since SDK 0.44.0 the host finds every stat in the running game by its name, and the numbers of `GameStats` never change again. A game patch that moves stat ids therefore no longer breaks a compiled plugin. A stat that is too new for `GameStats` shows up as a number above 1,000,000 that no enum member uses. Never compare a `GameStats` with a raw stat id that you read from game memory yourself.

```csharp
if (entity.TryGetComponent<Stats>(out var stats))
{
    // Check whether the entity is dead (stat-driven classification)
    if (stats.TryGetStat(GameStats.is_dead, out var dead) && dead > 0)
        return;

    // Check active weapon set
    bool dualWield = stats.CurrentWeaponIndex == 1;
}
```

## `Player`

Player-specific data. Present only on player entities.

| Member | Type | Description |
|---|---|---|
| `Name` | `string` | Character name. Updated only when the address first changes. |
| `Level` | `int` | Character level. |
| `Xp` | `uint` | Current experience points. |

```csharp
if (area.Player.TryGetComponent<Player>(out var playerComp))
{
    var text = $"{playerComp.Name}  Lv.{playerComp.Level}";
}
```

## `Chest`

State of a chest entity.

| Member | Type | Description |
|---|---|---|
| `IsOpened` | `bool` | `true` if the chest has been opened. |
| `IsStrongbox` | `bool` | `true` if this is a strongbox. |
| `StrongboxDatRow` | `IntPtr` | Pointer to the `StrongboxTypes.dat` row for this chest, or `IntPtr.Zero` when it is not a strongbox. Use this for a raw read of strongbox-type metadata. |
| `IsLabelVisible` | `bool` | `true` if the chest label is visible (breach/legion/normal chests). |

```csharp
if (entity.TryGetComponent<Chest>(out var chest) && !chest.IsOpened)
{
    // highlight unopened chest
}
```

## `Shrine`

| Member | Type | Description |
|---|---|---|
| `IsUsed` | `bool` | `true` if the shrine has been activated. |

```csharp
if (entity.TryGetComponent<Shrine>(out var shrine) && !shrine.IsUsed)
{
    // draw shrine indicator
}
```

## `MinimapIcon`

| Member | Type | Description |
|---|---|---|
| `IconName` | `string?` | Icon key from MinimapIcons.dat (e.g. `"RewardChestExpedition"`). `null` if not set. |

```csharp
if (entity.TryGetComponent<MinimapIcon>(out var icon) && icon.IconName != null)
    Log.Info($"minimap icon: {icon.IconName}", Name);
```

## `Targetable`

| Member | Type | Description |
|---|---|---|
| `IsTargetable` | `bool` | `true` if the entity is attackable and passes the game's own targetable rule. |
| `IsHighlightable` | `bool` | The game's own targetable flag. It must be `true` for the entity to be targetable, except for the few entity types the game always lets you target. |
| `IsTargettedByPlayer` | `bool` | `true` while the player's cursor is actively targeting this entity. |
| `HiddenfromPlayer` | `bool` | `true` when the entity is hidden from the player (contributes `false` to the combined `IsTargetable`). |
| `NeedsTrue` | `bool` | Internal flag that must be `true` for the entity to be targetable. |
| `MeetsQuestState` | `bool` | `true` when the entity's quest-state requirement is satisfied. |
| `NeedsFalse` | `bool` | `true` when the game tracks the entity's item requirement. The game does not use it to decide whether the entity is targetable, and since SDK 0.44.0 neither does `IsTargetable`. |

`IsTargetable` follows the rule the game uses when it picks a target. Besides the flags above, the rule uses a few that the SDK does not expose, so do not rebuild it from the individual flags. They are useful for debugging why a specific entity is not selectable.

```csharp
if (entity.TryGetComponent<Targetable>(out var targetable) && targetable.IsTargetable)
{
    // entity is interactable
}

// Debug why an entity is not targetable
if (entity.TryGetComponent<Targetable>(out var t) && !t.IsTargetable)
{
    Log.Info($"highlightable={t.IsHighlightable} hidden={t.HiddenfromPlayer} " +
             $"needsTrue={t.NeedsTrue} questOk={t.MeetsQuestState}", Name);
}
```

## `Transitionable`

For doors, levers, and similar interactive objects.

| Member | Type | Description |
|---|---|---|
| `CurrentState` | `int` | Transition state index (0 = closed/default, 1 = open; varies by object type). |

```csharp
if (entity.TryGetComponent<Transitionable>(out var door))
    Log.Info($"door state: {door.CurrentState}", Name);
```

## `TriggerableBlockage`

| Member | Type | Description |
|---|---|---|
| `IsBlocked` | `bool` | `true` if the blockage is currently closed/active. |

```csharp
if (entity.TryGetComponent<TriggerableBlockage>(out var blockage) && blockage.IsBlocked)
    Log.Info($"blocked: {entity.Path}", Name);
```

## `Charges`

Flask or skill charges.

| Member | Type | Description |
|---|---|---|
| `Current` | `int` | Current number of charges. |
| `PerUseCharge` | `int` | Charges consumed per use. |
| `MaxCharges` | `int` | Maximum charges the item can hold. Read once per component address, like `PerUseCharge`. |

```csharp
// PerUseCharge is 0 for items without a per-use cost (and before the component is read), so guard the division.
if (entity.TryGetComponent<Charges>(out var charges) && charges.PerUseCharge > 0)
{
    int uses = charges.Current / charges.PerUseCharge;
    var text = $"uses available: {uses}";
}
```

## `Stack`

Item stack size.

| Member | Type | Description |
|---|---|---|
| `Count` | `int` | Current stack size. |
| `MaxCount` | `int` | Maximum stack size for this item's base type; `0` when unavailable. |

```csharp
if (item.TryGetComponent<Stack>(out var stack))
{
    var text = $"stack: {stack.Count}/{stack.MaxCount}";
}
```

## `Quality`

Item quality. Present on items that can have quality.

| Member | Type | Description |
|---|---|---|
| `ItemQuality` | `int` | Quality in percent (e.g. `20` for 20%). |

```csharp
if (item.TryGetComponent<Quality>(out var quality))
{
    var text = $"quality: {quality.ItemQuality}%";
}
```

## `SkillGem`

Present on skill/support gem items.

| Member | Type | Description |
|---|---|---|
| `Level` | `int` | Gem level. |

```csharp
if (item.TryGetComponent<SkillGem>(out var gem))
{
    var text = $"gem level: {gem.Level}";
}
```

## `RenderItem`

Inventory-icon art path. Uniquely identifies an item's base/unique visual.

| Member | Type | Description |
|---|---|---|
| `ResourcePath` | `string` | Art path of the item's inventory icon, e.g. `Art/2DItems/.../AmorMandragora.dds`. Empty when unavailable. |

```csharp
if (item.TryGetComponent<RenderItem>(out var render))
    Log.Info($"art: {render.ResourcePath}", Name);
```

## `Sockets`

Present on items with gem / jewel / soul-core sockets. Exposes each socket's type, the address of the item socketed into it, and that item's metadata path. All three arrays are index-aligned (one entry per socket, in slot order).

| Member | Type | Description |
|---|---|---|
| `SocketTypes` | `SocketType[]` | Type of each socket: `None`, `Gem`, `Jewel`, `SoulCore`, `Delve` (`OriathHub.RemoteEnums.SocketType`). |
| `SocketedItemAddresses` | `IntPtr[]` | Entity address of the item socketed into each slot; `IntPtr.Zero` when empty. Socketed items are **not** valid world entities — wrap one with `new Item(address)` (see [Wrapping an entity or item address](world.md#wrapping-an-entity-or-item-address)) to read its components. |
| `SocketedItemPaths` | `string[]` | Metadata path of the socketed item, e.g. `Metadata/Items/SoulCores/TalismanSpecial7`; empty string when the socket is empty. |

```csharp
using OriathHub.RemoteEnums;                             // SocketType
using OriathHub.RemoteObjects.States.InGameStateObjects; // Item

if (item.TryGetComponent<Sockets>(out var sockets))
{
    for (var i = 0; i < sockets.SocketTypes.Length; i++)
    {
        var path = sockets.SocketedItemPaths[i];
        var occupant = string.IsNullOrEmpty(path) ? "(empty)" : path;
        Log.Info($"Socket {i}: {sockets.SocketTypes[i]} -> {occupant}", Name);

        // Need the socketed item's own components (e.g. its Quality)? Wrap the address:
        var address = sockets.SocketedItemAddresses[i];
        if (address != IntPtr.Zero && new Item(address).TryGetComponent<Quality>(out var quality))
            Log.Info($"  quality {quality.ItemQuality}", Name);
    }
}
```

## `Animated`

Animated entity (projectile, summoned object). Only updated when the address first changes.

| Member | Type | Description |
|---|---|---|
| `Path` | `string` | Asset path of the animated entity. |
| `Id` | `uint` | ID of the animated entity. |

```csharp
if (entity.TryGetComponent<Animated>(out var animated))
    Log.Info($"animated {animated.Id}: {animated.Path}", Name);
```

## `StateMachine`

Multi-state objects such as bosses and interactive objects.

| Member | Type | Description |
|---|---|---|
| `States` | `IReadOnlyList<StateMachineState>` | All states in the machine. |
| `GetListenerObjects(maxListeners = 64)` | `IReadOnlyList<IntPtr>` | Addresses of the objects listening to this machine — the scripted behaviours the game attaches to an entity, such as an encounter's own controller. Read on demand; returns empty when the machine reports more than `maxListeners`. You supply the layout of whatever object you expect there. |

**`StateMachineState` properties:**

| Member | Type | Description |
|---|---|---|
| `Name` | `string` | State name. |
| `Value` | `long` | Current state value (0 often means inactive). |

```csharp
if (entity.TryGetComponent<StateMachine>(out var sm))
{
    foreach (var state in sm.States)
    {
        if (state.Value != 0)
            Log.Info($"{state.Name} = {state.Value}", Name);
    }
}
```

## `NPC` / `DiesAfterTime`

Marker components with no public properties. Their presence drives entity classification:

- `NPC` — the entity is an NPC.
- `DiesAfterTime` — the entity is a temporary hostile (timed death).

```csharp
if (entity.TryGetComponent<NPC>(out _))
    Log.Info($"npc: {entity.Path}", Name);

if (entity.TryGetComponent<DiesAfterTime>(out _))
    Log.Info($"temporary entity: {entity.Path}", Name);
```
