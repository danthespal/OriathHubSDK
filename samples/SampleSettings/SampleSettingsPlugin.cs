namespace OriathHub.Plugins.SampleSettings
{
    using ImGuiNET;
    using OriathHub.Plugin;
    using OriathHub.RemoteEnums;
    using OriathHub.RemoteObjects.Components;
    using OriathHub.Utils;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Numerics;

    /// <summary>
    ///     Life and mana bars, to show every kind of setting. You describe the settings as a list, and OriathHub
    ///     draws them. The page of this plugin has three tabs, because it overrides three methods:
    ///     <see cref="DrawDashboard"/>, <see cref="GetSettings"/> and <see cref="DrawAdvancedSettings"/>.
    ///     You can turn it on and look at its page without the game.
    /// </summary>
    public sealed class SampleSettingsPlugin : PluginBase
    {
        private static readonly Vector4 White = Vector4.One;

        private SampleSettingsData settings = new();
        private bool toggleKeyWasDown;

        // DrawUI fills these every frame. The dashboard only shows them, so it never reads the memory of the game.
        private (int Now, int Full)? life;
        private (int Now, int Full)? mana;

        /// <inheritdoc/>
        public override string Name => "Sample: Settings";

        /// <inheritdoc/>
        public override string Description => "Life and mana bars that show every kind of setting.";

        /// <inheritdoc/>
        public override string Author => "OriathHub";

        /// <inheritdoc/>
        public override string Version => "1.0.0";

        /// <inheritdoc/>
        public override void OnEnable(bool isGameOpened) => this.settings = this.LoadSettings<SampleSettingsData>();

        /// <inheritdoc/>
        public override void SaveSettings() => this.SaveSettings(this.settings);

        /// <summary>The Dashboard tab: what the plugin does now. Leave it out if there is nothing to show.</summary>
        /// <inheritdoc/>
        public override IEnumerable<PluginSetting> DrawDashboard()
        {
            if (this.life is not { } lifeNow || this.mana is not { } manaNow)
            {
                yield return new NoteSetting("Now", "Not in an area") { Hint = "Enter an area to see your life and mana here." };
                yield break;
            }

            yield return new FactsSetting("Now", "Values", new Fact("Life", $"{lifeNow.Now}"), new Fact("Mana", $"{manaNow.Now}"));
            yield return new ProgressSetting("Now", "Life", Part(lifeNow), $"{lifeNow.Now} of {lifeNow.Full}");
            yield return new ListSetting(
                "Bars",
                "Bars",
                [new ListColumn("Bar"), new ListColumn("Full", 120), new ListColumn(string.Empty, 100)],
                [this.Row("Life bar", lifeNow, this.settings.Life), this.Row("Mana bar", manaNow, this.settings.Mana)]);
        }

        /// <summary>
        ///     The Settings tab. OriathHub asks for the list several times a second and after every change, so only
        ///     build it here. To hide a setting that has no effect now, leave it out.
        /// </summary>
        /// <inheritdoc/>
        public override IEnumerable<PluginSetting> GetSettings()
        {
            // Settings with the same first text are together in one box with that title.
            yield return new SwitchSetting("Bars", "Show bars", this.settings.Show, on => this.settings.Show = on)
            {
                Hint = "The bars are only there while you are in an area.",
                Keywords = "visible overlay", // The search finds the setting by these words too.
            };
            yield return new KeySetting("Bars", "Key", this.settings.ToggleKey, key => this.settings.ToggleKey = key)
            {
                Hint = "Shows and hides the bars while you play.",
                CanClear = true,
            };

            if (!this.settings.Show)
            {
                yield break;
            }

            yield return new ChoiceSetting(
                "Bars", "Place", (int)this.settings.Place, Enum.GetNames<BarPlace>(), place => this.settings.Place = (BarPlace)place);
            yield return new TextSetting("Bars", "Title", this.settings.Title, title => this.settings.Title = title)
            {
                Placeholder = "No title",
            };

            // Tabs are for things that have the same settings. Each one can have a preview.
            yield return new TabsSetting("Look", "Bars", [this.Tab("Life", 0.7f, this.settings.Life), this.Tab("Mana", 0.2f, this.settings.Mana)]);

            // A list that the user can add to, change and sort. A row is a list of cells, one for every column.
            yield return new TableSetting<LowRule>(
                "Low values",
                "Colors",
                [TableColumn.Switch("On"), TableColumn.Text("Name", required: true), TableColumn.Number("Below %"), TableColumn.Color("Color")],
                this.settings.LowRules,
                new LowRule(true, string.Empty, 50, White),
                rule => [rule.On, rule.Name, rule.Below, rule.Color],
                cells => new LowRule((bool)cells[0], (string)cells[1], (int)cells[2], (Vector4)cells[3]),
                rules => this.settings.LowRules = rules)
            {
                Hint = "The first rule that fits gives the bar its color.",
            };
        }

        /// <summary>The Advanced tab: what most players never have to change.</summary>
        /// <inheritdoc/>
        public override IEnumerable<PluginSetting> DrawAdvancedSettings()
        {
            yield return new SliderSetting("Position", "Distance from the edge", this.settings.Distance, 0, 600, value => this.settings.Distance = value)
            {
                Unit = "px",
                HighestTyped = 2000, // The slider ends at 600, but the user can type more.
            };
            yield return new ButtonSetting("Reset", "All settings", "Reset", () => this.settings = new SampleSettingsData())
            {
                Confirm = "Set everything back to how it was at first?",
            };
        }

        /// <inheritdoc/>
        public override void DrawUI()
        {
            this.ReadValues();

            // Only listen to keys while the user is in the game, and not while they type somewhere else.
            if (FocusHelper.IsGameForeground() && HotkeyHelper.IsPressedOnce(this.settings.ToggleKey, ref this.toggleKeyWasDown))
            {
                this.settings.Show = !this.settings.Show;
            }

            if (!this.settings.Show || !FocusHelper.ShouldDrawGameOverlayVisuals() ||
                this.life is not { } lifeNow || this.mana is not { } manaNow)
            {
                return;
            }

            // The background list draws straight over the game, without a window. 0, 0 is the left top corner of the
            // game, wherever it is on the screen, so only its size counts here.
            var drawList = ImGui.GetBackgroundDrawList();
            var game = Core.Process.WindowArea.Size;
            var middle = game.Width / 2f;
            var y = this.settings.Place == BarPlace.Top ? this.settings.Distance : game.Height - this.settings.Distance;
            foreach (var (look, value) in new[] { (this.settings.Life, lifeNow), (this.settings.Mana, manaNow) })
            {
                if (look.Show)
                {
                    this.DrawBar(drawList, new Vector2(middle - (look.Width / 2f), y), look, value);
                    y += look.Height + 4;
                }
            }
        }

        private static float Part((int Now, int Full) value) => value.Full > 0 ? Math.Clamp((float)value.Now / value.Full, 0f, 1f) : 0f;

        private void ReadValues()
        {
            this.life = null;
            this.mana = null;
            if (Core.States.GameCurrentState == GameStateTypes.InGameState &&
                Core.States.InGameStateObject.CurrentAreaInstance.Player.TryGetComponent<Life>(out var component))
            {
                this.life = (component.Health.Current, component.Health.Total);
                this.mana = (component.Mana.Current, component.Mana.Total);
            }
        }

        private Vector4 ColorOf(BarLook look, float part) =>
            this.settings.LowRules.FirstOrDefault(rule => rule.On && part * 100 < rule.Below)?.Color ?? look.Color;

        private void DrawBar(ImDrawListPtr drawList, Vector2 min, BarLook look, (int Now, int Full) value)
        {
            var part = Part(value);
            var size = new Vector2(look.Width, look.Height);
            var text = $"{this.settings.Title} {value.Now}".Trim();
            drawList.AddRectFilled(min, min + size, ImGuiHelper.Color(new Vector4(0f, 0f, 0f, look.Background)));
            drawList.AddRectFilled(min, min + new Vector2(size.X * part, size.Y), ImGuiHelper.Color(this.ColorOf(look, part)));
            drawList.AddText(min + ((size - ImGui.CalcTextSize(text)) / 2f), ImGuiHelper.Color(White), text);
        }

        private ListCell[] Row(string name, (int Now, int Full) value, BarLook look) =>
        [
            name,
            ListCell.Bar(Part(value), $"{Part(value):P0}"),
            ListCell.Button(look.Show ? "Hide" : "Show", () => look.Show = !look.Show),
        ];

        private SettingTab Tab(string name, float examplePart, BarLook look) => new(name, LookSettings(look))
        {
            Color = look.Color,
            Previews = [new SettingPreview(name, canvas => this.DrawPreview(canvas, look, examplePart))],
        };

        private static IEnumerable<PluginSetting> LookSettings(BarLook look)
        {
            yield return new SwitchSetting("Bar", "Show", look.Show, on => look.Show = on);
            yield return new ColorSetting("Bar", "Color", look.Color, color => look.Color = color);
            yield return new SliderSetting("Bar", "Empty part", look.Background, 0f, 1f, value => look.Background = value)
            {
                Step = 0.05,
                Hint = "How visible the empty part is.",
            };
            yield return new SliderSetting("Size", "Width", look.Width, 50, 600, value => look.Width = value) { Unit = "px" };
            yield return new SliderSetting("Size", "Height", look.Height, 6, 40, value => look.Height = value) { Unit = "px" };
        }

        // The same bar as DrawBar, but with PreviewCanvas: a preview is not drawn with ImGui.
        private void DrawPreview(PreviewCanvas canvas, BarLook look, float part)
        {
            var min = new Vector2(-look.Width / 2f, 0);
            var max = new Vector2(look.Width / 2f, look.Height);
            canvas.Fill(min, max, new Vector4(0f, 0f, 0f, look.Background));
            canvas.Fill(min, new Vector2(min.X + (look.Width * part), max.Y), this.ColorOf(look, part));
            canvas.Text(new Vector2(0, (look.Height - canvas.TextSize) / 2f), $"{this.settings.Title} {part * 1000:0}".Trim(), canvas.TextSize, White, align: 0.5f);

            // A click on the bar goes to its settings.
            canvas.Part("Bar", min, max);
        }
    }
}
