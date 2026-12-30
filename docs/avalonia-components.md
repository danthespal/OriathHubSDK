# Avalonia components

The window of OriathHub is made with [Avalonia](https://avaloniaui.net). This page shows every component that you can put on the page of your plugin: what it looks like, the code for it, and what else it can do.

**On this page:** [How it works](#how-it-works) · [All components](#all-components) · [Arrange them](#arrange-them) · [A complete page](#a-complete-page)

- **To change something:** [Switch](#switch) · [Slider](#slider) · [Choice](#choice) · [Key](#key) · [Text box](#text-box) · [Color](#color) · [Table to edit](#table-to-edit)
- **To do something:** [Button](#button)
- **To show something:** [Note](#note) · [Facts](#facts) · [Progress bar](#progress-bar) · [List](#list)
- **To put others in:** [Tabs and previews](#tabs-and-previews)

## How it works

You do not write XAML, and you do not add Avalonia to your project. You return a list of small C# objects, and OriathHub makes the Avalonia controls:

```text
your plugin                              the OriathHub window
new SwitchSetting(...)      ----->       a ToggleButton with a name and a hint
the action you gave it      <-----       the user clicks it
```

You get all of this without any code: the style of the window in light and dark, the size the user chose, the keyboard, screen readers, and **Search everything**.

- Your plugin runs on the thread that draws over the game, and Avalonia has a thread of its own. The list is the safe way from one to the other. The actions you give to a component run on **your** thread, so they can use the game data and your fields.
- OriathHub asks for the list several times a second while the page is open. A value that changed shows by itself.
- You cannot add an Avalonia control or window of your own. The components below are the ones there are.

Return them from one of these methods of your plugin:

| Method | Tab on your page |
|---|---|
| `DrawDashboard()` | **Dashboard**: live values, and the buttons needed most |
| `GetSettings()` | **Settings** |
| `DrawAdvancedSettings()` | **Advanced**: what most players never change |

## All components

| Component | Class | Avalonia control | Before, with ImGui |
|---|---|---|---|
| [Switch](#switch) | `SwitchSetting` | `ToggleButton` | `ImGui.Checkbox` |
| [Slider](#slider) | `SliderSetting` | `Slider` and `TextBox` | `ImGui.SliderInt`, `SliderFloat`, `DragInt`, `InputInt` |
| [Choice](#choice) | `ChoiceSetting` | `ListBox` side by side, or `ComboBox` | `ImGui.Combo`, `RadioButton` |
| [Key](#key) | `KeySetting` | `Button` that waits for a key | `ImGuiHelper.HotkeyComboBox` |
| [Text box](#text-box) | `TextSetting` | `TextBox` | `ImGui.InputText` |
| [Color](#color) | `ColorSetting` | `Button` with a color picker in a `Flyout` | `ImGui.ColorEdit4` |
| [Button](#button) | `ButtonSetting` | `Button` | `ImGui.Button` |
| [Note](#note) | `NoteSetting` | `TextBlock` | `ImGui.TextWrapped` |
| [Facts](#facts) | `FactsSetting` | Large `TextBlock`s side by side | `ImGui.Text` |
| [Progress bar](#progress-bar) | `ProgressSetting` | `ProgressBar` | `ImGui.ProgressBar` |
| [List](#list) | `ListSetting` | A table with `TextBlock`, `ProgressBar` and `Button` | `ImGui.BeginTable` |
| [Table to edit](#table-to-edit) | `TableSetting<T>` | A table with `ToggleButton`, `TextBox`, `ComboBox`, `AutoCompleteBox` and colors | `ImGui.BeginTable` with controls in it |
| [Tabs](#tabs-and-previews) | `TabsSetting` | `ListBox` that shows one group at a time | `ImGui.BeginTabBar` |

Every component starts with the same two texts: the **section**, which is the title of the box it is in, and the **label**, which is its name. All of them also have:

| Property | What it does |
|---|---|
| `Hint` | A short text under the name |
| `Keywords` | Other words that the search finds it by |

In the code below, `settings` is an object of your own [settings class](plugin-lifecycle.md#settings).

## Switch

For something that is on or off.

![A switch](images/switch.png)

```csharp
yield return new SwitchSetting("Overlay", "Show overlay", settings.Show, on => settings.Show = on)
{
    Hint = "Draws the bars above monsters.",
};
```

After the section and the label come the value **now**, and an action that gets the **new** value. All components that change something work like this.

## Slider

For a number. The user drags it, or types it in the box next to it.

![Two sliders](images/slider.png)

```csharp
yield return new SliderSetting("Size", "Width", settings.Width, 20, 300, width => settings.Width = width) { Unit = " px" };
yield return new SliderSetting("Size", "Opacity", settings.Opacity, 0f, 1f, opacity => settings.Opacity = opacity) { Step = 0.05 };
```

It takes the lowest and the highest number too. With `int` values it moves by 1, and with `float` values by 0.1.

| Property | What it does |
|---|---|
| `Step` | The smallest change |
| `Unit` | A text behind the number |
| `LowestTyped`, `HighestTyped` | Lets the user type more than the slider reaches |
| `Color` | The color of the filled part |

## Choice

For one of a few options. They are side by side, or in a list that opens with `Dropdown = true`. Use the list for more than four options, or for long names.

![A choice side by side, and one that opens](images/choice.png)

```csharp
yield return new ChoiceSetting("Place", "Position", (int)settings.Position, Enum.GetNames<BarPosition>(),
    chosen => settings.Position = (BarPosition)chosen);
yield return new ChoiceSetting("Place", "League", Array.IndexOf(leagues, settings.League), leagues,
    chosen => settings.League = leagues[chosen]) { Dropdown = true };
```

The value is the **place** of the option in the list, from 0. Use -1 when nothing is chosen yet.

## Key

For a key or a mouse button. The user clicks it, and presses the new one.

![A key with a button to clear it](images/key.png)

```csharp
yield return new KeySetting("Keys", "Show and hide", settings.Key, key => settings.Key = key) { CanClear = true };
```

With `CanClear`, the user can leave it without a key, which gives 0. [React to a key](examples.md#react-to-a-key) shows how to use it.

## Text box

For a text. It is saved when the user presses Enter or leaves the box.

![A text box, and one with a button](images/text.png)

```csharp
yield return new TextSetting("Texts", "Title", settings.Title, title => settings.Title = title) { Placeholder = "No title" };
yield return new TextSetting("Texts", "New name", "", name => settings.Names.Add(name)) { Placeholder = "Name", Button = "Add" };
```

`Placeholder` shows while the box is empty. With `Button`, a click on it sends the text and empties the box.

## Color

For a color. A click opens a color picker, and the user can type the color too.

![A color](images/color.png)

```csharp
yield return new ColorSetting("Colors", "Bar", settings.BarColor, color => settings.BarColor = color);
yield return new ColorSetting("Colors", "Edge", settings.EdgeColor, color => settings.EdgeColor = color) { Solid = true };
```

The value is a `Vector4` with red, green, blue and opacity from 0 to 1. `Solid` leaves out the opacity. To draw with it over the game, use `ImGuiHelper.Color(settings.BarColor)`.

## Button

To do something.

![Two buttons](images/button.png)

```csharp
yield return new ButtonSetting("Data", "Kill count", "Reset", () => kills = 0);
yield return new ButtonSetting("Data", "All settings", "Default", () => settings = new MySettings())
{
    Confirm = "Set everything back to how it was at first?",
};
```

The third text is the one on the button. With `Confirm`, a click first opens this question. Leave the button out of the list while it can do nothing.

The action runs on the thread that draws, so do not wait in it. Start slow work in a [`Task`](examples.md#get-something-from-the-internet).

## Note

For a text to read, for example when there is nothing to show yet.

![A note](images/note.png)

```csharp
yield return new NoteSetting("Now", "Not in an area") { Hint = "Enter an area to see your life here." };
```

The label is its title, and `Hint` is the text.

## Facts

For a few values to read at a glance.

![Three values side by side](images/facts.png)

```csharp
yield return new FactsSetting("This area", "Values",
    new Fact("Level", $"{areaLevel}"), new Fact("Monsters", $"{monsters}"), new Fact("Kills", $"{kills}"))
{
    Hint = "Since you entered the area",
};
```

More than four go on in the next line. The label is only for the search.

## Progress bar

For how far something is.

![A progress bar](images/progress.png)

```csharp
yield return new ProgressSetting("Progress", "Maps done", mapsDone / 142.0, $"{mapsDone} of 142");
```

It is filled from 0 to 1, and green when it is full.

## List

For a table to read, with texts, bars and buttons.

![A list with a colored mark, a bar, a number and a button](images/list.png)

```csharp
yield return new ListSetting("Rules", "Rules",
    [new ListColumn("Rule"), new ListColumn("Cooldown", 140), new ListColumn("Used", 70) { Right = true }, new ListColumn("", 90)],
    rules.Select(rule => new ListCell[]
    {
        ListCell.Text(rule.Name, rule.On ? Green : Gray),
        ListCell.Bar(rule.CooldownPart),
        $"{rule.Used}",
        ListCell.Button("Test", rule.Test),
    }));
```

Every row needs a cell for every column. The first cell is the name of the row, so give every row its own. A column without a width gets the room that is left.

## Table to edit

For a list that the user can change. The last row is for a new item.

![A table with a switch, a text, a number and a color in every row](images/table.png)

```csharp
yield return new TableSetting<Rule>("Monsters", "Highlighted monsters",
    [TableColumn.Switch("On"), TableColumn.Text("Name", required: true), TableColumn.Number("Size"), TableColumn.Color("Color")],
    settings.Monsters,
    new Rule(true, "", 10, Red),                                                       // what a new row starts with
    rule => [rule.On, rule.Name, rule.Size, rule.Color],                               // from an item to cells
    cells => new Rule((bool)cells[0], (string)cells[1], (int)cells[2], (Vector4)cells[3]), // and back
    monsters => settings.Monsters = monsters);
```

There are also columns with a choice, and with a search in many options. See [Lists](settings-page.md#lists).

## Tabs and previews

For a few things that have the same settings, such as a bar for each kind of monster. A tab has its own components in it. A preview shows what they look like over the game.

![Tabs with a preview and settings](images/tabs.png)

```csharp
yield return new TabsSetting("Bars", "Bars",
[
    new SettingTab("Normal", [new SwitchSetting("Bar", "Show", settings.ShowNormal, on => settings.ShowNormal = on)]) { Color = Gray },
    new SettingTab("Rare", [new ColorSetting("Bar", "Color", settings.RareColor, color => settings.RareColor = color)])
    {
        Color = settings.RareColor,
        Previews = [new SettingPreview("Full", canvas => canvas.Fill(new Vector2(-60, 0), new Vector2(60, 12), settings.RareColor))],
    },
]);
```

You draw a preview on a `PreviewCanvas`, not with ImGui. See [Previews](settings-page.md#previews) for all it can draw.

## Arrange them

You do not set places or sizes. The order of your list is the order on the page:

- Components with the **same section** next to each other are in one box, with the section as its title.
- An **empty section** has no title.
- Leave a component out of the list to hide it. Put it back, and it appears:

```csharp
yield return new SwitchSetting("Text", "Show text", settings.Show, on => settings.Show = on);
if (settings.Show)
    yield return new ColorSetting("Text", "Text color", settings.TextColor, color => settings.TextColor = color);
```

Do not use the same label twice in one section. [Rules](settings-page.md#rules) has the rest.

## A complete page

A dashboard with live values, and a page with settings:

```csharp
namespace OriathHub.Plugins.MyPlugin
{
    using OriathHub.Plugin;
    using OriathHub.RemoteEnums;
    using OriathHub.RemoteObjects.Components;
    using System;
    using System.Collections.Generic;

    public sealed class MySettings
    {
        public bool WarnMe = true;
        public int WarnBelow = 40;
    }

    public sealed class MyPlugin : PluginBase
    {
        private MySettings settings = new();
        private (int Now, int Full)? life;

        public override string Name => "My Plugin";
        public override string Description => "Shows your life.";

        public override void OnEnable(bool isGameOpened) => settings = LoadSettings<MySettings>();

        public override void SaveSettings() => SaveSettings(settings);

        // Read the game here, and only show the result in DrawDashboard
        public override void DrawUI()
        {
            life = Core.States.GameCurrentState == GameStateTypes.InGameState &&
                Core.States.InGameStateObject.CurrentAreaInstance.Player.TryGetComponent<Life>(out var component)
                    ? (component.Health.Current, component.Health.Total)
                    : null;
        }

        public override IEnumerable<PluginSetting> DrawDashboard()
        {
            if (life is not { } now)
            {
                yield return new NoteSetting("Now", "Not in an area") { Hint = "Enter an area to see your life here." };
                yield break;
            }

            var part = (double)now.Now / Math.Max(1, now.Full);
            yield return new ProgressSetting("Now", "Life", part, $"{now.Now} of {now.Full}");
            if (settings.WarnMe && part * 100 < settings.WarnBelow)
                yield return new NoteSetting("Now", "Low life") { Hint = "Use a flask." };
        }

        public override IEnumerable<PluginSetting> GetSettings()
        {
            yield return new SwitchSetting("Warning", "Warn me", settings.WarnMe, on => settings.WarnMe = on);
            if (settings.WarnMe)
                yield return new SliderSetting("Warning", "Below", settings.WarnBelow, 1, 100, value => settings.WarnBelow = value) { Unit = "%" };
        }
    }
}
```

The sample [SampleSettings](../samples/SampleSettings) is a whole plugin with every component. It also works without the game.
