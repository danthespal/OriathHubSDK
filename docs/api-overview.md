# API reference

Everything a plugin reads begins at the static class `OriathHub.Core`. OriathHub reads the game and gives you the result as normal C# objects. You only read them.

## Where to start

```csharp
// Almost everything is only there while the player is in an area
if (Core.States.GameCurrentState != GameStateTypes.InGameState)
    return;

var game  = Core.States.InGameStateObject;
var area  = game.CurrentAreaInstance;    // the player, entities, terrain
var world = game.CurrentWorldInstance;   // a place in the game -> a place on the screen
var ui    = game.GameUi;                 // the game's windows and maps

if (area.Player.TryGetComponent<Life>(out var life))
{
    var text = $"{life.Health.Current} life";
}
```

```text
Core
├── Process                      the game's window, raw memory
├── States
│   ├── GameCurrentState         login, loading, in an area...
│   └── InGameStateObject
│       ├── CurrentAreaInstance
│       │   ├── Player           an Entity
│       │   ├── AwakeEntities    every Entity near the player
│       │   │   └── TryGetComponent<Life / Render / Buffs / ...>
│       │   └── ServerDataObject inventories, flasks, league data
│       ├── CurrentWorldInstance TryWorldToScreen
│       └── GameUi               large map, stash, atlas map...
├── Prices                       item prices
├── CurrentAreaLoadedFiles       files the area loaded
└── Overlay                      textures
```

## Pages

| Page | Look here for |
|---|---|
| [The host](api/core.md) | `Core`, the game state, [events](api/core.md#coroutine-events), [logging](api/core.md#logging), [files](api/core.md#files), [is the game in front?](api/core.md#focus-helpers) |
| [The area and its entities](api/world.md) | [`AreaInstance`](api/world.md#area-instance), [`Entity`](api/world.md#entity), [world to screen](api/world.md#world-data), [kill counts](api/world.md#kill-tracking), [preloaded files](api/world.md#preloaded-files) |
| [Components](api/components.md) | What an entity is made of: [`Life`](api/components.md#life), [`Render`](api/components.md#render) (position), [`Buffs`](api/components.md#buffs), [`Stats`](api/components.md#stats), [`Mods`](api/components.md#mods), and 20 more |
| [Items and prices](api/items-and-prices.md) | [Inventories](api/items-and-prices.md#server-data-and-inventories), [prices](api/items-and-prices.md#shared-item-prices) |
| [The game's windows and maps](api/ui-panels.md) | [Which windows are open](api/ui-panels.md#all-panels), [large map and minimap](api/ui-panels.md#draw-on-the-large-map-and-the-minimap), [stash cells](api/ui-panels.md#visible-stash-and-inventory-cells), [finding a window yourself](api/ui-panels.md#working-with-ui-elements), [controller mode](api/ui-panels.md#controller-mode) |
| [League content](api/league-content.md) | [Expedition](api/league-content.md#expedition), [Conquerors of Wraeclast](api/league-content.md#conquerors-of-wraeclast), [Sanctum map](api/league-content.md#sanctum-floor-map) |
| [Drawing, keys and the mouse](api/drawing-and-input.md) | [drawing and textures](api/drawing-and-input.md#drawing), [drawing helpers](api/drawing-and-input.md#drawing-helpers), [keys](api/drawing-and-input.md#input), [mouse](api/drawing-and-input.md#mouse-control) |
| [Raw memory](api/raw-memory.md) | [Reading a struct](api/raw-memory.md#read-a-struct), [objects of your own](api/raw-memory.md#custom-remote-objects), [`.dat` tables](api/raw-memory.md#reading-datdatc64-tables-by-name) |

For the methods of your own plugin class, see [Plugin lifecycle](plugin-lifecycle.md). For what goes on its page, see [Avalonia components](avalonia-components.md).

A version in brackets, such as *(SDK 0.36.0)*, is the first SDK that has the member.

## See more in your editor

The package has the documentation of every public member, so your editor shows it while you type. Browse `OriathHub.RemoteObjects` and `OriathHub.RemoteObjects.Components` to see what there is.

The layouts of the game's own structs are not in the package. Use the classes above, or [describe the fields you need yourself](api/raw-memory.md#read-a-struct).
