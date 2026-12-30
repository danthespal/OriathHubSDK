namespace OriathHub.Plugins.SampleMonsterOverlay
{
    using ClickableTransparentOverlay.Win32;
    using System.Numerics;

    /// <summary>What the plugin saves.</summary>
    public sealed class SampleMonsterOverlaySettings
    {
        /// <summary>Whether the plugin draws anything.</summary>
        public bool Show = true;

        /// <summary>The key that turns the drawing on and off.</summary>
        public VK ToggleKey = VK.F7;

        /// <summary>Whether the monsters are also on the large map.</summary>
        public bool ShowOnMap = true;

        /// <summary>The color of rare monsters.</summary>
        public Vector4 RareColor = new(1f, 0.85f, 0.2f, 1f);

        /// <summary>The color of unique monsters.</summary>
        public Vector4 UniqueColor = new(1f, 0.5f, 0.15f, 1f);
    }
}
