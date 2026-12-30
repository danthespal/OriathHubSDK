namespace OriathHub.Plugins.SampleStashPricing
{
    using Coroutine;
    using ImGuiNET;
    using OriathHub.CoroutineEvents;
    using OriathHub.Plugin;
    using OriathHub.Pricing;
    using OriathHub.RemoteEnums;
    using OriathHub.RemoteObjects.States.InGameStateObjects;
    using OriathHub.RemoteObjects.UiElement;
    using OriathHub.Utils;
    using System.Collections.Generic;
    using System.Numerics;

    /// <summary>
    ///     Shows a price over every item in the open stash tab. It shows how to ask OriathHub for data that it only
    ///     reads when a plugin needs it, and how to use the item prices that all plugins share.
    /// </summary>
    public sealed class SampleStashPricingPlugin : PluginBase
    {
        private IReadOnlyList<PricedCell> pricedCells = [];

        /// <inheritdoc />
        public override string Name => "Sample: Stash Pricing";

        /// <inheritdoc />
        public override string Description => "Shows a price over every item in the open stash tab.";

        /// <inheritdoc />
        public override string Author => "OriathHub";

        /// <inheritdoc />
        public override string Version => "2.0.0";

        /// <inheritdoc />
        public override void OnEnable(bool isGameOpened)
        {
            // A lease: OriathHub reads the stash as long as somebody holds one. Without it, VisibleStashItems is
            // empty. TrackDisposable gives it back when the plugin is turned off, also after an error.
            this.TrackDisposable(ImportantUiElements.RequestVisibleStashItems());
            this.StartCoroutine(this.UpdatePrices(), "SampleStashPricing.UpdatePrices");
        }

        /// <inheritdoc />
        public override void OnDisable() => this.pricedCells = [];

        /// <inheritdoc />
        public override IEnumerable<PluginSetting> DrawDashboard()
        {
            var prices = Core.Prices.GetStatus(Core.Prices.League);
            var updated = prices.HasData ? $"{prices.UpdatedUtc.ToLocalTime():g}" : prices.IsLoading ? "Loading" : "Never";
            yield return new FactsSetting("Prices", "Prices", new Fact("Updated", updated), new Fact("Items with a price", $"{this.pricedCells.Count}"));
            if (!string.IsNullOrEmpty(prices.Error))
            {
                yield return new NoteSetting("Prices", "The last update failed") { Hint = prices.Error };
            }

            yield return new ButtonSetting("Prices", "Get new prices", "Refresh", () => Core.Prices.RequestRefresh(Core.Prices.League));
        }

        /// <inheritdoc />
        public override void DrawUI()
        {
            if (!FocusHelper.ShouldDrawGameOverlayVisuals())
            {
                return;
            }

            var drawList = ImGui.GetBackgroundDrawList();
            foreach (var cell in this.pricedCells)
            {
                // Just above the cell, so that it does not cover the item.
                var text = $"{cell.Price.ExaltedValue:0.##} ex";
                var size = ImGui.CalcTextSize(text) + new Vector2(4f, 2f);
                var min = cell.Element.Position - new Vector2(0f, size.Y);
                drawList.AddRectFilled(min, min + size, 0x99000000);
                drawList.AddText(min + new Vector2(2f, 1f), 0xFFFFFFFF, text);
            }
        }

        // PostPerFrameDataUpdate comes in every frame after OriathHub read the game and before DrawUI. Do the work
        // for a drawing here when it is more than a few lines, so that DrawUI only draws.
        private IEnumerator<Wait> UpdatePrices()
        {
            while (true)
            {
                yield return new Wait(OriathEvents.PostPerFrameDataUpdate);
                var priced = new List<PricedCell>();
                if (Core.States.GameCurrentState == GameStateTypes.InGameState)
                {
                    foreach (var cell in Core.States.InGameStateObject.GameUi.VisibleStashItems)
                    {
                        if (Core.Prices.TryGetPrice(cell.Entry.Item, Core.Prices.League, out var price))
                        {
                            priced.Add(new PricedCell(cell.Element, price));
                        }
                    }
                }

                this.pricedCells = priced;
            }
        }

        private readonly record struct PricedCell(UiElementBase Element, ItemPrice Price);
    }
}
