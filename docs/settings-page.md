# Your plugin's settings page

What the OriathHub window builds from your plugin, and how to make a settings page that is easy to use. For when each method is called, see [Plugin lifecycle](plugin-lifecycle.md).

## The two window layouts

The player chooses how the OriathHub window looks, under **App settings > Appearance > Window layout**. Your plugin runs in both layouts without extra code, but they show its page differently.

| | Tiles (new), the default | Side list (old) |
|---|---|---|
| Finding a plugin | A tile on the **My plugins** tab | A row in the list on the left |
| `Name` | On the tile, on the page and in search results | In the list and on the page |
| `Description` | On the tile and the page | On the page's **About** tab |
| `Author`, `Version` | **About** in the plugin's menu (the three dots) | Under the name and on the **About** tab |
| Tabs on the page | **Settings**, plus **Dashboard** and **Advanced** when you override them; no tabs when there is only **Settings** | The same tabs, always shown, plus **About** |
| Sections | A button for each section, plus **Everything** | No buttons: the player always sees your whole `DrawSettings()` |
| Search | All plugins, App settings and Tools at once | Only the page that is open |
| While the plugin is off | The description and a **Turn on** button; your draw methods are not called | **Your draw methods are called**, with the controls greyed out |
| **Reload** | In the plugin's menu | A button at the top of the page |
| Loadouts, plugin updates | On **My plugins** | No loadouts; updates only on the Marketplace page |

Make one page that works in both:

- **Give each section a visible heading in `DrawSettings()`**, as in the [example below](#draw-the-page-from-the-same-list). In the side list, headings are the only thing that divides a long page.
- **Make drawing safe while the plugin is off.** In the side list, `DrawDashboard()`, `DrawSettings()`, `DrawAdvancedSettings()` and the search entries' draw delegates can run before the first `OnEnable` and after `OnDisable`. Give your settings field an initial value (`private MySettings settings = new();`), and do not assume that textures or other things you load in `OnEnable` exist.
- **Do not name a tab or button of one layout in your texts.** Name the setting instead.

If your page really needs to differ, `Core.OHSettings.WindowLayout` tells you which layout is on (SDK 0.38.0). Read it each time you draw, because the player can change it at any moment. A plugin that reads it fails on older OriathHub versions that do not have the field.

```csharp
// State is in OriathHub.Settings.
bool sideList = Core.OHSettings.WindowLayout == State.WindowLayoutKind.SideList;
```

## What the window shows

This is the tiles layout; the table above lists what differs in the side list.

| You provide | Where the player sees it |
|---|---|
| `Name` | On the plugin's tile, at the top of its page, and in search results. Keep it short: a long name is cut on the tile. |
| `Description` | One line under the name on the tile, in full when the tile is hovered, and at the top of the page. Say what the plugin does in one sentence. Search looks in it too. |
| `Author`, `Version` | Under **About** in the plugin's menu (the three dots). |
| `GetSearchableSettings()` | In search results, and as section buttons on the plugin's page. |

You do not write any code for the on/off switch, **Reload**, loadouts, updates or error messages. When your plugin throws while drawing its page, the player sees the error there in both layouts. The tiles also show other problems, such as a failed load or an error in `DrawUI()`.

## Sections and search

Each `SettingSearchEntry` has a section, a label, a draw delegate and optional keywords.

- **Search** (both layouts) compares the text with the label, the section and the keywords. Put words that players may type and that are not in the label in the keywords, for example `"color"` when the label says "colour".
- **Section buttons** (tiles only) appear when you use two or more section names other than `Dashboard`, `Settings` and `Advanced`. A button shows only the entries of that section. **Everything** shows your own `DrawSettings()`.
- With only a few settings, put them all in one section named `Settings`. No buttons appear, and search still works.
- Name a section after what the player wants to change ("Prices", "Map icons"), not after how it works.
- Keep the entries of a section next to each other. Otherwise its heading appears more than once in the results.

## Draw the page from the same list

If `DrawSettings()` draws the list, the page and the search can never differ. You also do not need your own tab bar, which would repeat the section buttons in the tiles layout. The headings divide the page in both layouts.

```csharp
public override void DrawSettings()
{
    string? section = null;
    foreach (var entry in GetSearchableSettings())
    {
        if (entry.Section != section)
        {
            section = entry.Section;
            ImGui.SeparatorText(section);
        }

        entry.Draw();
    }
}

public override IEnumerable<SettingSearchEntry> GetSearchableSettings() => new[]
{
    new SettingSearchEntry("Overlay", "Show overlay",
        () => ImGui.Checkbox("Show overlay", ref settings.ShowOverlay), "hide visible"),
    new SettingSearchEntry("Overlay", "Text colour",
        () => ImGui.ColorEdit4("Text colour", ref settings.TextColour), "color"),
    new SettingSearchEntry("Total value", "Show total value", DrawTotalValue, "sum worth position"),
};

// A setting and the ones that depend on it are one entry.
private void DrawTotalValue()
{
    ImGui.Checkbox("Show total value", ref settings.ShowTotal);
    if (settings.ShowTotal)
    {
        ImGui.Indent();
        ImGui.DragFloat2("Position", ref settings.TotalPosition);
        ImGui.Unindent();
    }
}
```

Every widget on the page needs its own label. When two share one, add a hidden part: `"Position##total"`.

`GetSearchableSettings()` also runs while the plugin is off, possibly before `OnEnable`. Only build the list in it. Read settings and game state inside the draw delegates. In the tiles layout these run only while the plugin is on; in the side list they can also run while it is off.

## Show only what applies now

The tiles layout follows these rules. A plugin's page feels part of it when it does the same.

1. **Show an action only when it can do something.** Hide it otherwise, instead of greying it out. A button may stay grey while the player is still filling in the form it belongs to.
2. **Put the action on the thing it acts on.** For example, delete a rule from its own row.
3. **Never make right-click the only way.** Offer the same menu from a visible button.
4. **Offer the fix next to the problem.** If a setting needs another one to be on, show that switch there.
5. **Never move what is under the mouse.** Let new content appear below the control that caused it, not above it.

Use the **Advanced** tab only for technical values that most players never change.
