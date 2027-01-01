# Your plugin's settings page

What the OriathHub window builds from your plugin, and how to make a settings page that is easy to use. For when each method is called, see [Plugin lifecycle](plugin-lifecycle.md). The sample [SampleSettings](../samples/SampleSettings) uses everything on this page, and also works without the game.

The page is made of [Avalonia components](avalonia-components.md). That page shows a picture and the code of each one. You return them as a list, and OriathHub shows them. Everything the player reads or changes belongs here: settings, buttons, tables and live values. ImGui is only for drawing over the game in `DrawUI()`. Do not make windows or controls with it.

## What the window shows

| You provide | Where the player sees it |
|---|---|
| `Name` | In the list on the **Plugins** tab, at the top of your plugin's page, and in search results. Keep it short: a long name is cut in the list. |
| `Description` | At the top of the page. Say what the plugin does in one sentence. |
| `Author`, `Version` | Under the name on the page, when you set them. |
| `GetSettings()` or `DrawSettings()` | On the page, and in search results. |
| `DrawDashboard()`, `DrawAdvancedSettings()` | On tabs of their own, see [Dashboard, Settings and Advanced](#dashboard-settings-and-advanced). |

You do not write any code for the on/off switch, **Reload**, loadouts, updates or error messages. While your plugin is off, the page shows a button to turn it on. Every page ends with the tab **About**, with the loadouts and the folder of your plugin. When your plugin throws while its settings are read or drawn, the player sees the error on its page.

## Describe your settings

Override `GetSettings()` and return your settings as a list. The OriathHub window then draws them on your plugin's page in its own style, finds them in **Search everything**, and calls you back with the new value when the user changes one. You write no layout, and nothing opens over the game.

```csharp
public override IEnumerable<PluginSetting> GetSettings()
{
    yield return new SwitchSetting("Overlay", "Show overlay", settings.ShowOverlay, on => settings.ShowOverlay = on)
    {
        Hint = "Draws the bars above monsters.",
        Keywords = "hide visible",
    };

    // Only there while it means something. The window moves to it when it appears out of view.
    if (settings.ShowOverlay)
    {
        yield return new SliderSetting("Overlay", "Width", settings.Width, 20, 300, width => settings.Width = width) { Unit = " px" };
        yield return new ColorSetting("Overlay", "Text colour", settings.TextColour, colour => settings.TextColour = colour);
    }

    yield return new ButtonSetting("Reset", "Default settings", "Reset", () => settings = new MySettings());
}
```

Every setting starts with a **section**, which is the title it is shown under, and a **label**, which is its name. Then come its value now and what to do with a new one.

| Kind | Value | More |
|---|---|---|
| `SwitchSetting` | `bool` | |
| `SliderSetting` | `int` or `float`, with the lowest and highest value | `Step` (1 for `int`, 0.1 for `float`), `Unit`, `LowestTyped` and `HighestTyped` when the user can type more than the slider reaches, `Color` |
| `ChoiceSetting` | The place of the chosen option, from 0, and the options | `Dropdown` for more than four options or long names |
| `KeySetting` | `VK` | `CanClear` when no key (0) is allowed |
| `TextSetting` | `string` | `Placeholder`, and `Button` to send the text with a button |
| `ColorSetting` | `Vector4`, as in ImGui | `Solid` when it cannot be see-through |
| `TableSetting<T>` | A list the user can edit, see [below](#lists) | |
| `ButtonSetting` | The text on the button, and what it does | `Confirm`, a question to ask first |
| `NoteSetting` | None. The text is its `Hint` | |
| `TabsSetting` | Tabs with settings, see [below](#tabs) | |
| `FactsSetting`, `ProgressSetting`, `ListSetting` | None. They only show values, see [below](#show-values) | |

See [Avalonia components](avalonia-components.md#all-components) for what each one looks like. All of them also have `Hint`, a short text under the name, and `Keywords`, other words the search finds it by.

For an enum, use its number and your own names:

```csharp
yield return new ChoiceSetting("Overlay", "Position", (int)settings.Position, new[] { "Above", "Below" },
    chosen => settings.Position = (BarPosition)chosen);
```

### Rules

- **Only build the list.** It is asked for several times a second while the window is open, and once more for every change. Read your settings fields, but no game memory and no files, and do not call ImGui.
- **Do not use the same label twice in a section** of the same page or tab. The window could not tell which one was changed, so the list is refused with an error.
- **Return the settings of a section one after the other**, in the order to show them.
- **You do not need to save.** The host calls `SaveSettings()` when the window is hidden.
- Everything runs on the render thread, like the rest of your plugin. Start slow work from a button, but do not wait for it there.
- The list is only asked for while your plugin is on.
- When one of these methods throws, the player sees the error on your plugin's page instead of the settings it describes. Your other tabs and other plugins are not affected.

### Dashboard, Settings and Advanced

A plugin's page can have up to three tabs of its own, before the tab **About** that every plugin has. Each one is a method that returns a list of settings, just like `GetSettings()`. Override only what you need:

| Method | Tab | For |
|---|---|---|
| `DrawDashboard()` | **Dashboard** | What the plugin is doing now, and the buttons needed most |
| `GetSettings()` or `DrawSettings()` | **Settings** | The everyday controls |
| `DrawAdvancedSettings()` | **Advanced** | Technical values that most players rarely change |

- A tab is only there when you override its method. A plugin that only overrides `GetSettings()` has the tabs **Settings** and **About**, and one that overrides none of them has only **About**.
- `GetSettings()` and `DrawSettings()` fill the same tab. Use one of them. When you override both, the settings of `DrawSettings()` come last.
- The first tab you have is open when the player first opens the page. After that, the page remembers the last one.
- All rules above apply to the three methods too. The search finds the settings on every tab.
- Do not override `DrawDashboard()` to return an empty list. When there is nothing to show yet, return a `NoteSetting` that says what to do.

```csharp
public override IEnumerable<PluginSetting> DrawDashboard()
{
    yield return new FactsSetting("Now", "Rules now", new Fact("Profile", profile.Name), new Fact("Rules on", $"{on} of {rules.Count}"))
    {
        Hint = paused ? "Rules are paused" : "Rules are running",
    };
    yield return new ButtonSetting("Now", "Pause all rules", paused ? "Go on" : "Pause", () => paused = !paused);
    yield return new ListSetting(
        "Rules",
        "Rules",
        new[] { new ListColumn("Rule"), new ListColumn("Cooldown", 140), new ListColumn("Fired", 70) { Right = true }, new ListColumn("", 80) },
        rules.Select(rule => new ListCell[]
        {
            ListCell.Text(rule.Name, rule.On ? Green : Gray),
            ListCell.Bar(rule.CooldownPart, rule.IsReady ? "Ready" : "Cooling down"),
            $"{rule.Fired}",
            ListCell.Button("Test", rule.Test),
        }));
}
```

### Show values

These kinds only show something. They work on every tab, but are made for a dashboard. The window asks for the list several times a second, so the values stay up to date by themselves.

| Kind | Shows |
|---|---|
| `FactsSetting` | A few large values side by side, each a `Fact` with a name and a value. The `Hint` is above them |
| `ProgressSetting` | A bar, filled from 0 to 1, with a short text next to it |
| `ListSetting` | A table with texts, bars and buttons |

- A `ListSetting` takes columns and rows. Every row needs a cell for every column: `ListCell.Text`, `ListCell.Bar`, `ListCell.Button`, or just a `string`.
- The **first cell is the name of the row**. A button finds its row by it when the rows changed between the click and your code, so give every row its own name.
- Give the section and the label of a `ListSetting` the same text to show the title only once.
- `Right` puts the texts of a column at the right, which makes numbers easy to compare.
- A column with the width 0 gets the room that is left. In a narrow window, the table scrolls sideways.
- A full bar is green.

### Lists

`TableSetting<T>` shows a list with a row for each item. The user can change cells, add rows and remove them.

```csharp
yield return new TableSetting<Rule>(
    "Rules",
    "Highlighted monsters",
    new[] { TableColumn.Switch("On"), TableColumn.Text("Path", required: true), TableColumn.Number("Size") },
    settings.Rules,
    new Rule { On = true, Size = 10 },
    rule => new object[] { rule.On, rule.Path, rule.Size },
    cells => new Rule { On = (bool)cells[0], Path = (string)cells[1], Size = (int)cells[2] },
    rules => settings.Rules = rules);
```

After the columns come the list now, what a new row starts with, how to get the cells of an item, how to make an item from cells, and where to put the new list.

| Column | Its cells |
|---|---|
| `TableColumn.Switch` | `bool` |
| `TableColumn.Text` | `string` |
| `TableColumn.Number` | `int`, not negative |
| `TableColumn.Choice` | `int`, the place of the chosen option |
| `TableColumn.Search` | `string`, one of many options that the user finds by typing. With `anyText: true` the options are only suggestions, and the user can type something else |
| `TableColumn.Color` | `Vector4`, as for `ColorSetting` |

`TableColumn.For(...)` shows a column only in rows where the **first choice** of the row is one of the given places. Columns next to each other that are not for every row share one place. Use it when the options of a name depend on what it is the name of:

```csharp
new[]
{
    TableColumn.Choice("Kind", new[] { "Map", "Biome" }, 160),
    TableColumn.Search("Name", mapNames, required: true).For(0),
    TableColumn.Search("Name", biomeNames, required: true).For(1),
}
```

Every column still needs a cell in every row, also the ones that do not show.

- A changed row becomes a **new** item, made from its cells. Show every field that must not get lost. Items whose row was not changed stay the same objects.
- A column with the width 0 gets the room that is left. The others have to leave some: a table is about 750 pixels wide.

### Tabs

Use `TabsSetting` when your plugin has a few things that all have the same settings, such as one bar for each kind of monster. Each tab has its own list of settings. The user sees one tab at a time, and one section of it. The search finds the settings of all tabs.

```csharp
yield return new TabsSetting("", "Bars", settings.Bars.Select(bar => new SettingTab(bar.Name, GetBarSettings(bar))
{
    Color = bar.TabColour,
    Previews = new[]
    {
        new SettingPreview("Damaged", canvas => DrawBar(canvas, bar, life: 0.6f)),
        new SettingPreview("Full", canvas => DrawBar(canvas, bar, life: 1f)),
    },
}));
```

- An empty section shows no title above the tabs. The label is only for screen readers.
- Two tabs cannot have the same name, and a tab cannot have tabs in it.
- `Color` puts a small mark in front of the name.
- A tab that appears after a change, for example when the user adds something, is opened at once.

### Previews

`Previews` are drawings above the settings of a tab that show what they look like over the game. The user sees every change in them at once. With more than one, the user chooses between them by name.

You draw on a `PreviewCanvas`, in the same sizes as over the game. The window enlarges the drawing to fit and centers it. 0 is the middle from left to right.

```csharp
private static void DrawBar(PreviewCanvas canvas, BarSettings bar, float life)
{
    var min = new Vector2(-bar.Width / 2f, 0);
    var max = new Vector2(bar.Width / 2f, bar.Height);
    canvas.Fill(min, max, bar.BackColour);
    canvas.Fill(min, max with { X = min.X + (bar.Width * life) }, bar.LifeColour);
    canvas.Part("Life", min, max);
    canvas.Text(new Vector2(0, -canvas.TextSize), "4.2K", canvas.TextSize, bar.TextColour, align: 0.5f, part: "Text");
}
```

| Method | Draws |
|---|---|
| `Fill`, `Frame`, `Line` | A filled box, the edge of a box, a line |
| `Picture` | An image file, stretched over a box and multiplied with a color. Use a full path, for example with `DllDirectory` |
| `Text` | One line of text. `align` says if the point is its start (0), middle (0.5) or end (1) |
| `Part` | Nothing. It marks an area that opens a section of the tab when the user clicks it |

- Do not call ImGui and do not measure text: the window has another font. Use `align`, and `canvas.TextSize` where you use `ImGui.GetFontSize()` over the game.
- Use made-up values, not the game's. The preview has to work without the game.
- To keep the preview equal to the real thing, let one method draw both. Give it a small interface of your own with these calls, one version that uses ImGui and one that uses the canvas.

## Show only what applies now

The OriathHub window follows these rules. A plugin's page feels part of it when it does the same.

1. **Show an action only when it can do something.** Hide it otherwise, instead of greying it out. A button may stay grey while the player is still filling in the form it belongs to.
2. **Put the action on the thing it acts on.** For example, delete a rule from its own row.
3. **Never make right-click the only way.** Offer the same menu from a visible button.
4. **Offer the fix next to the problem.** If a setting needs another one to be on, show that switch there.
5. **Never move what is under the mouse.** Let new content appear below the control that caused it, not above it.

Put technical values that most players rarely change on the **Advanced** tab, with `DrawAdvancedSettings()`.
