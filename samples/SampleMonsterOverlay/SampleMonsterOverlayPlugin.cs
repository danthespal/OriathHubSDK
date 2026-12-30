namespace OriathHub.Plugins.SampleMonsterOverlay
{
    using Coroutine;
    using ImGuiNET;
    using OriathHub.CoroutineEvents;
    using OriathHub.Plugin;
    using OriathHub.RemoteEnums;
    using OriathHub.RemoteEnums.Entity;
    using OriathHub.RemoteObjects.Components;
    using OriathHub.RemoteObjects.UiElement;
    using OriathHub.Utils;
    using System.Collections.Generic;
    using System.Numerics;

    /// <summary>
    ///     Marks rare and unique monsters over the game world and on the large map. It shows how to go through the
    ///     entities, read their components, and turn a place in the game into a place on the screen.
    /// </summary>
    public sealed class SampleMonsterOverlayPlugin : PluginBase
    {
        // The ids of all rare and unique monsters that were seen in this area.
        private readonly HashSet<uint> seen = [];
        private SampleMonsterOverlaySettings settings = new();
        private bool toggleKeyWasDown;

        /// <inheritdoc/>
        public override string Name => "Sample: Monster Overlay";

        /// <inheritdoc/>
        public override string Description => "Marks rare and unique monsters in the world and on the large map.";

        /// <inheritdoc/>
        public override string Author => "OriathHub";

        /// <inheritdoc/>
        public override string Version => "1.0.0";

        /// <inheritdoc/>
        public override void OnEnable(bool isGameOpened)
        {
            this.settings = this.LoadSettings<SampleMonsterOverlaySettings>();

            // OriathHub ends the coroutine when the plugin is turned off, so there is no OnDisable for it.
            this.StartCoroutine(this.ForgetOldArea(), "SampleMonsterOverlay.AreaChanged");
        }

        /// <inheritdoc/>
        public override void OnDisable() => this.seen.Clear();

        /// <inheritdoc/>
        public override void SaveSettings() => this.SaveSettings(this.settings);

        /// <inheritdoc/>
        public override IEnumerable<PluginSetting> DrawDashboard()
        {
            yield return new FactsSetting("This area", "Monsters", new Fact("Rare and unique seen", $"{this.seen.Count}"));
        }

        /// <inheritdoc/>
        public override IEnumerable<PluginSetting> GetSettings()
        {
            yield return new SwitchSetting("Monsters", "Show", this.settings.Show, on => this.settings.Show = on);
            yield return new KeySetting("Monsters", "Key", this.settings.ToggleKey, key => this.settings.ToggleKey = key) { CanClear = true };
            yield return new SwitchSetting("Monsters", "On the large map", this.settings.ShowOnMap, on => this.settings.ShowOnMap = on);
            yield return new ColorSetting("Colors", "Rare", this.settings.RareColor, color => this.settings.RareColor = color);
            yield return new ColorSetting("Colors", "Unique", this.settings.UniqueColor, color => this.settings.UniqueColor = color);
        }

        /// <inheritdoc/>
        public override void DrawUI()
        {
            if (FocusHelper.IsGameForeground() && HotkeyHelper.IsPressedOnce(this.settings.ToggleKey, ref this.toggleKeyWasDown))
            {
                this.settings.Show = !this.settings.Show;
            }

            if (!this.settings.Show || Core.States.GameCurrentState != GameStateTypes.InGameState || !FocusHelper.ShouldDrawGameOverlayVisuals())
            {
                return;
            }

            var area = Core.States.InGameStateObject.CurrentAreaInstance;
            if (!area.Player.TryGetComponent<Render>(out var player))
            {
                return;
            }

            foreach (var (_, entity) in area.AwakeEntities)
            {
                // Test what costs nothing first. Every TryGetComponent below reads the memory of the game.
                // IsValid is false for an entity that is too far away to get updates. Useless is a dead or hidden one.
                if (!entity.IsValid || entity.EntityType != EntityTypes.Monster ||
                    entity.EntityState is EntityStates.Useless or EntityStates.MonsterFriendly)
                {
                    continue;
                }

                if (!entity.TryGetComponent<ObjectMagicProperties>(out var properties) || properties.Rarity is not (Rarity.Rare or Rarity.Unique) ||
                    !entity.TryGetComponent<Life>(out var life) || !life.IsAlive ||
                    !entity.TryGetComponent<Render>(out var monster))
                {
                    continue;
                }

                this.seen.Add(entity.Id);
                var color = ImGuiHelper.Color(properties.Rarity == Rarity.Unique ? this.settings.UniqueColor : this.settings.RareColor);
                DrawInWorld(monster, $"{life.Health.CurrentInPercent()}%", color);
                if (this.settings.ShowOnMap)
                {
                    DrawOnLargeMap(player, monster, color);
                }
            }
        }

        // The background list draws straight over the game, without a window.
        private static void DrawInWorld(Render monster, string text, uint color)
        {
            // False means that the place is behind the camera. It can still be outside the screen; ImGui cuts that off.
            var world = Core.States.InGameStateObject.CurrentWorldInstance;
            if (!world.TryWorldToScreen(monster.WorldPosition, monster.TerrainHeight, out var feet))
            {
                return;
            }

            var drawList = ImGui.GetBackgroundDrawList();
            drawList.AddCircle(feet, ImGuiHelper.Scaled(24f), color, 0, 2f);
            drawList.AddText(feet - new Vector2(ImGui.CalcTextSize(text).X / 2f, 0f), color, text);
        }

        private static void DrawOnLargeMap(Render player, Render monster, uint color)
        {
            var map = Core.States.InGameStateObject.GameUi.LargeMap;
            if (!map.IsVisible)
            {
                return;
            }

            // The map uses grid positions, and the player is in its middle.
            var center = map.Center + map.Shift + map.DefaultShift;
            var fromPlayer = new Vector2(
                monster.GridPosition.X - player.GridPosition.X,
                monster.GridPosition.Y - player.GridPosition.Y);
            var place = center + LargeMapHelper.GridDeltaToMapPixels(fromPlayer, monster.TerrainHeight - player.TerrainHeight, map.Zoom);
            ImGui.GetBackgroundDrawList().AddCircleFilled(place, ImGuiHelper.Scaled(5f), color);
        }

        // A coroutine waits for an event without blocking anything. This one runs once for every new area.
        private IEnumerator<Wait> ForgetOldArea()
        {
            while (true)
            {
                yield return new Wait(RemoteEvents.AreaChanged);
                this.seen.Clear();
            }
        }
    }
}
