namespace OriathHub.Plugins.SampleHelloWorld
{
    using ImGuiNET;
    using OriathHub.Plugin;
    using OriathHub.RemoteEnums;
    using OriathHub.RemoteObjects.Components;
    using OriathHub.Utils;
    using System.Collections.Generic;
    using System.Numerics;

    /// <summary>
    ///     The smallest complete plugin: live values on its page in the OriathHub window, one line of text over the
    ///     game, and one setting that is saved. Copy this folder to start your own.
    ///     OriathHub looks for exactly one sealed class that derives from <see cref="PluginBase"/>.
    /// </summary>
    public sealed class SampleHelloWorldPlugin : PluginBase
    {
        private SampleHelloWorldSettings settings = new();
        private int entities;
        private (int Now, int Full)? life;

        /// <inheritdoc/>
        public override string Name => "Sample: Hello World";

        /// <inheritdoc/>
        public override string Description => "Shows your life and how many entities are around you.";

        /// <inheritdoc/>
        public override string Author => "OriathHub";

        /// <inheritdoc/>
        public override string Version => "2.0.0";

        /// <summary>
        ///     The picture next to the name, made of SVG path data in a space of 24 by 24. Leave this out to get
        ///     the default one.
        /// </summary>
        public override PluginIcon Icon { get; } = new()
        {
            Lines = "M4 5h16v14h-16z M8 9h8",
            AccentLines = "M8 14h5",
        };

        /// <summary>Runs when the plugin is turned on.</summary>
        /// <inheritdoc/>
        public override void OnEnable(bool isGameOpened)
        {
            this.settings = this.LoadSettings<SampleHelloWorldSettings>();
            Log.Info("Hello from the log file, oriathhub.log.", this.Name);
        }

        /// <summary>Runs when the settings have to be saved. You never have to call it yourself.</summary>
        public override void SaveSettings() => this.SaveSettings(this.settings);

        /// <summary>
        ///     The Dashboard tab, for what the plugin does now. OriathHub asks for it several times a second, so it
        ///     only shows what <see cref="DrawUI"/> has read.
        /// </summary>
        /// <inheritdoc/>
        public override IEnumerable<PluginSetting> DrawDashboard()
        {
            if (this.life is not { } now)
            {
                yield return new NoteSetting("Now", "Not in an area") { Hint = "Enter an area to see your life here." };
                yield break;
            }

            yield return new FactsSetting("Now", "Values", new Fact("Life", $"{now.Now}"), new Fact("Entities", $"{this.entities}"));
        }

        /// <summary>The Settings tab. Describe the settings, and the OriathHub window shows them.</summary>
        /// <inheritdoc/>
        public override IEnumerable<PluginSetting> GetSettings()
        {
            yield return new SwitchSetting("Text", "Show text", this.settings.ShowText, on => this.settings.ShowText = on)
            {
                Hint = "Your life, in the corner of the game.",
            };
        }

        /// <summary>
        ///     Runs every frame, to draw over the game. This is the only place for ImGui, and only for drawing:
        ///     windows, buttons and texts to read belong on the page of the plugin.
        /// </summary>
        public override void DrawUI()
        {
            this.ReadValues();
            if (this.settings.ShowText && this.life is { } now && FocusHelper.ShouldDrawGameOverlayVisuals())
            {
                // 0, 0 is the left top corner of the game.
                ImGui.GetBackgroundDrawList().AddText(new Vector2(20, 20), ImGuiHelper.Color(255, 255, 255, 255), $"Life: {now.Now} of {now.Full}");
            }
        }

        private void ReadValues()
        {
            this.life = null;

            // Almost everything about the game is only there while the player is in an area.
            if (Core.States.GameCurrentState != GameStateTypes.InGameState)
            {
                return;
            }

            var area = Core.States.InGameStateObject.CurrentAreaInstance;
            this.entities = area.AwakeEntities.Count;

            // An entity is made of components. Always ask with TryGetComponent: one can be missing.
            if (area.Player.TryGetComponent<Life>(out var component))
            {
                this.life = (component.Health.Current, component.Health.Total);
            }
        }
    }
}
