namespace OriathHub.Plugins.SampleCustomMemory
{
    using Coroutine;
    using OriathHub.CoroutineEvents;
    using OriathHub.Plugin;
    using OriathHub.RemoteEnums;
    using System;
    using System.Collections.Generic;

    /// <summary>
    ///     Reads data that the SDK has no class for: <see cref="WorldItem"/> is a component of your own, and
    ///     <see cref="ComponentHeader"/> an object of your own. Look for a class in the SDK first. It gets the new
    ///     offsets after a game patch by itself, and yours do not.
    /// </summary>
    public sealed class SampleCustomMemoryPlugin : PluginBase
    {
        private readonly ComponentHeader playerLife = new();
        private int itemsOnGround;

        /// <inheritdoc/>
        public override string Name => "Sample: Custom Memory";

        /// <inheritdoc/>
        public override string Description => "Reads a component and an object that the SDK has no class for.";

        /// <inheritdoc/>
        public override string Author => "OriathHub";

        /// <inheritdoc/>
        public override string Version => "1.0.0";

        /// <inheritdoc/>
        public override void OnEnable(bool isGameOpened) => this.StartCoroutine(this.ReadGame(), "SampleCustomMemory.ReadGame");

        /// <summary>Shows what <see cref="ReadGame"/> has read on the page of the plugin.</summary>
        /// <inheritdoc/>
        public override IEnumerable<PluginSetting> DrawDashboard()
        {
            if (this.playerLife.Pointers is not [_, var owner])
            {
                yield return new NoteSetting("Now", "Not in an area") { Hint = "Enter an area to see what the plugin reads." };
                yield break;
            }

            yield return new FactsSetting(
                "Now", "Values", new Fact("Items on the ground", $"{this.itemsOnGround}"), new Fact("Owner of your Life", $"0x{owner:X}"));
        }

        // PerFrameDataUpdate is when OriathHub reads the game, so read your own objects then too.
        private IEnumerator<Wait> ReadGame()
        {
            while (true)
            {
                yield return new Wait(OriathEvents.PerFrameDataUpdate);
                this.itemsOnGround = 0;
                if (Core.States.GameCurrentState != GameStateTypes.InGameState)
                {
                    // Clear the object. An old address belongs to something else by now.
                    this.playerLife.Address = IntPtr.Zero;
                    continue;
                }

                var area = Core.States.InGameStateObject.CurrentAreaInstance;
                this.playerLife.Address = area.Player.TryGetComponentAddress("Life", out var address) ? address : IntPtr.Zero;
                foreach (var (_, entity) in area.AwakeEntities)
                {
                    // An owner that is another entity means that the address is old.
                    if (entity.IsValid && entity.TryGetComponent<WorldItem>(out var item) && item.Owner == entity.Address)
                    {
                        this.itemsOnGround++;
                    }
                }
            }
        }
    }
}
