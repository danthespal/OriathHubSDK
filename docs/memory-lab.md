# Memory Lab

Memory Lab is a window inside OriathHub for plugin authors. It shows what the SDK knows about the running game, with live values, and gives you the C# to read them in your plugin. When the SDK does not have something, it helps you find it yourself.

It only reads. It never changes anything in the game.

**Open it:** in the OriathHub settings, go to **Tools** and turn on **Memory Lab**. You can set two hotkeys there: one for the window and one for **Pick in game**.

| You want to | Go to |
|---|---|
| Get the C# for something you see in the game | [Pick in game](#from-the-game-to-c) |
| Find where a number or a name is | [Find](#find-where-is-this-value) |
| See what changes when you do something | [Watch](#watch-what-changes) |
| See many things at once while you play | [In game](#in-game-boxes-over-the-game) |
| Use data that the SDK does not have | [Raw and My fields](#when-the-sdk-does-not-have-it) |
| Read the game's own data tables | [Data tables](#data-tables) |

## From the game to C\#

This example finds out if a chest is open.

1. Stand near a chest and click **Pick in game**, at the top right of the window. The window hides.
2. Point at the chest. It gets an outline and a name. If the outline is on something else, turn the mouse wheel to go to a larger or smaller thing in the same place.
3. Click. The window comes back in **Browse**, with the chest open in the tree. The click does not reach the game. To stop without choosing, right-click or press Escape.
4. In the tree, choose **Chest** below the entity. On the right you see its values, for example `IsOpened`.
5. Press **Copy C#** next to `IsOpened`.

You get this:

```csharp
// Needs: using OriathHub; using OriathHub.RemoteObjects.Components;
// Runs for every entity with this path.
foreach (var entity in Core.States.InGameStateObject.CurrentAreaInstance.AwakeEntities.Values)
{
    if (entity.Path != "Metadata/Chests/StrongBoxes/Arcanist")
    {
        continue;
    }

    if (entity.TryGetComponent<Chest>(out var chest))
    {
        var isOpened = chest.IsOpened;
    }
}
```

The first line lists the `using` lines to add. The rest goes into a method of your plugin. Below it is in a complete plugin that writes "closed" on every closed chest. The path check is gone, because this plugin wants all chests:

```csharp
namespace MyCompany.ClosedChests
{
    using ImGuiNET;
    using OriathHub;
    using OriathHub.Plugin;
    using OriathHub.RemoteEnums;
    using OriathHub.RemoteObjects.Components;

    public sealed class ClosedChestsPlugin : PluginBase
    {
        public override string Name => "Closed Chests";

        public override string Description => "Writes a text on every closed chest.";

        public override void OnEnable(bool isGameOpened)
        {
        }

        public override void OnDisable()
        {
        }

        public override void DrawSettings()
        {
        }

        public override void SaveSettings()
        {
        }

        public override void DrawUI()
        {
            if (Core.States.GameCurrentState != GameStateTypes.InGameState)
            {
                return;
            }

            var world = Core.States.InGameStateObject.CurrentWorldInstance;
            foreach (var entity in Core.States.InGameStateObject.CurrentAreaInstance.AwakeEntities.Values)
            {
                if (!entity.IsValid || !entity.TryGetComponent<Chest>(out var chest) || chest.IsOpened ||
                    !entity.TryGetComponent<Render>(out var render))
                {
                    continue;
                }

                if (world.TryWorldToScreen(render.WorldPosition, out var screen))
                {
                    ImGui.GetBackgroundDrawList().AddText(screen, 0xFFFFFFFF, "closed");
                }
            }
        }
    }
}
```

A copied snippet shows how to reach one value. When your plugin needs several values, put them into one loop instead of pasting several loops.

### Browse without picking

The tree on the left starts at the same places as your code: the player, the entities, the area, the game UI and everything else on `Core`. Type in **Filter the tree** to shorten it.

- Values are live. **Not in the game right now** or **Not loaded right now** means that the C# is right, but there is nothing to read at this moment.
- Some data is **off** until somebody needs it, such as the atlas maps or the items in a stash tab. Press **Turn on**. It stays on while that part of the tree is open or chosen. Your plugin must ask for it too; the copied C# says how.
- **not in the SDK** means that the game has this component, but the SDK has no class for it. See [When the SDK does not have it](#when-the-sdk-does-not-have-it).

## Find: where is this value?

1. Type something you can see in the game, for example your current life, and press Enter.
2. **In the SDK** lists every place where the SDK has that value.
3. Too many results? Change the value in the game, for example take some damage. Then press **went down**. Only the results that went down stay. **went up**, **changed** and **stayed the same** work the same way.
4. Repeat until few are left, then press **Copy C#**.

A word also finds names in the SDK: `Health` finds the health values of `Life`.

The type of the text is a guess. Change it with **Type** when the guess is wrong. With **Search** you choose where to look: only the object chosen in Browse, that object and what it points to, everything in the area, or the UI.

**To find a window or button of the game**, choose **UI elements, hidden ones too**, and type a part of its name or its number of children. Closed windows are searched too, so you can find one before it opens.

## Watch: what changes?

Use this when you know what happens in the game, but not which value shows it.

| | Use it for | How |
|---|---|---|
| **One object over time** | "What changes when I open this?" | Choose an object, press **Take a snapshot**, wait until it is taken, do it in the game, then press **Compare** |
| **Two groups** | "What is different between opened and closed chests?" | Put objects into both groups, then press **Compare**. You see the values that tell the groups apart |
| **Side by side** | "Why do these two behave differently?" | Choose two objects. You see the values that are different, live |

- Values that change by themselves are hidden. For that, a snapshot first watches the object for a few seconds. Do nothing in the game until it says **Snapshot taken**.
- In **Two groups**, use at least two objects in each group, better more. With only one object in each, many values are different by chance.
- **Add all others** fills a group with everything around you of the same kind that is not in the other group. So pick the opened chests for the first group and add all others to the second.

## In game: boxes over the game

**Entity boxes** draws a box around the entities near you. Choose which ones by kind, a part of the path, a component they must have, and distance.

- Click a box. A small panel opens next to it, with the components, the values and **Copy C#**. The game does not get the clicks on a box. To play normally, turn the boxes off.
- **Pin** in that panel keeps it open, so you can follow several objects.
- **Show** next to a value writes that value on every box that has it, for example `IsOpened` on all chests. In Browse the same button is called **Show in game**. This is a quick way to test an idea before you write code.
- **Mark new entities and changed values** writes "new" or "changed" on the box for a moment.
- **UI outlines** does the same for the windows and buttons of the game. Hold **left Alt** and click an outline to open it. You can change the key. Without the key, your clicks go to the game.

The boxes stay while you use another tab. To see more of the game, fold the window with the arrow in its title.

## When the SDK does not have it

> **Note:** this part needs the **Raw** view. Versions of OriathHub that do not have it yet show no **Raw** button in Browse and no **My fields** tab.

A component without an SDK class, or a value that no SDK class has, is still in the game's memory. You need its *offset*: how many bytes after the start of the object it is. Memory Lab finds the offset and writes the code.

### 1. Find the value

There are three ways. All of them end in a row with an offset and a **Save** button.

- **You know the value:** search for it in Find. Look at the list **Not in the SDK**.
- **You know what changes it:** use Watch. Values outside the SDK are listed with their offset.
- **You want to look around:** choose the object in Browse and press **Raw**.

Raw shows the memory of the object, one row for each value:

| Column | Meaning |
|---|---|
| **Offset** | Where the value is in the object |
| **Whole number**, **Decimal** | The same bytes, read in two ways |
| **Looks like** | A guess: number, decimal number, text, pointer, list, map or empty |
| **Changes** | How often the value changed while you looked |

- **in SDK** means that the SDK already gives you these bytes. Press **SDK** to see them with their names.
- A pointer leads to more data. Click its arrow to look into it in place, or press **Open** to go there.
- Open a list to see its items. The size of an item is a guess. If the items do not line up, type another size.
- **Freeze** keeps the values, also when the object goes away. Useful for things that live only a moment.

### 2. Save it

Press **Save**, give the field a name, and check the type. Under the type you see the value as it is read now. If it makes no sense, the type or the offset is wrong.

If the value is behind a pointer, the pointer is saved too, because your code needs it to get there.

### 3. Copy the code

Open **My fields** and choose the field. The right side has the C# for the object, with all fields that you saved for it. Press **Copy C#** and put it into a new file of your plugin:

```csharp
// Made with Memory Lab. Check the offsets there after every game patch.
namespace MyFields
{
    using OriathHub;
    using OriathHub.RemoteObjects.States.InGameStateObjects;
    using System;
    using System.Runtime.InteropServices;

    /// <summary>Beam</summary>
    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct BeamFields
    {
        /// <summary>Length of the beam</summary>
        [FieldOffset(0x048)]
        public float Length;

        /// <summary>Reads the fields. Returns false when they are not there.</summary>
        public static bool TryRead(Entity entity, out BeamFields fields)
        {
            fields = default;
            if (!entity.TryGetComponentAddress("Beam", out var address))
            {
                return false;
            }

            return address != IntPtr.Zero && Core.Process.ReadMemory(address, out fields);
        }
    }
}
```

The offset here is made up. Use the one that you found. `TryGetComponentAddress` needs an SDK version after 0.39.0.

Then read it like this:

```csharp
if (BeamFields.TryRead(entity, out var beam))
{
    ImGui.Text($"Length: {beam.Length}");
}
```

A text or a list needs one more call. The comment above the field in the copied code says which one.

### 4. After a game patch

A patch can move your fields. The SDK is updated by OriathHub, but your own offsets are not.

1. Go to a place that has the objects, open **My fields** and press **Check all**.
2. **still right:** nothing to do.
3. **moved?:** press the button **Use** with the new offset if the value next to it makes sense. Nothing changes until you press it.
4. **looks different** or **cannot tell:** look at the value yourself, and find the field again if it is wrong.
5. **in the SDK now:** use the SDK instead and remove the field.
6. Copy the C# again and release a new version of your plugin.

Is the field useful for others too? **Suggest for the SDK** copies a short text that you can send to the OriathHub developers.

Your fields are saved in `configs/MemoryLabFields.json` in the OriathHub folder.

## Data tables

> **Note:** like Raw, this is not in every version of OriathHub yet.

The game keeps names, items, monsters and much more in its own tables. **Data tables** in Browse lists the ones that are loaded now.

- The game does not say what the columns are. Memory Lab guesses the size of a row and what each column holds. If the columns make no sense, type another row size.
- Choose a row to see its columns below each other. **Copy C#** gives you the code that reads one column of every row.
- A table that the SDK already reads shows no rows. You get the C# for the table.
- Read a table once and keep the result. Its content does not change while the game runs, and reading it every frame is slow. A game patch can change the row size and the columns.

See [Reading `.dat` tables](api-overview.md#reading-datdatc64-tables-by-name) in the API reference.

## If something does not work

| You see | Reason |
|---|---|
| **Could not be read right now** | The object is just being loaded or removed. Try again in a moment. |
| **Getting ready...** | Normal for a moment when you start to use raw memory, Find or Watch. |
| **Nothing found** in Find | The value is shown rounded or calculated in the game, or it is not in the chosen place. Try **Search everything in the area**, another type, or Watch. |
| A right value in Memory Lab, a wrong one in your plugin | Check that you read the same entity, and that you read it again each time. Do not keep components from an older frame. |
| The path has `@` and a number at the end | That is the monster's level. Compare only the part before the `@`. |
| Your plugin is slow | Do not search the UI or all entities several times per frame. See [Gotchas](gotchas.md#drawui-runs-every-rendered-frame). |

Reading game memory can carry account risk under the game's Terms of Service. Plugins must never write to the game. See [Account risk](../README.md#account-risk).
