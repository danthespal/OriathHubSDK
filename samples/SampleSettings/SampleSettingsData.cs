namespace OriathHub.Plugins.SampleSettings
{
    using ClickableTransparentOverlay.Win32;
    using System.Collections.Generic;
    using System.Numerics;

    /// <summary>Where the bars are on the screen.</summary>
    public enum BarPlace
    {
        /// <summary>At the bottom.</summary>
        Bottom,

        /// <summary>At the top.</summary>
        Top,
    }

    /// <summary>What the plugin saves.</summary>
    public sealed class SampleSettingsData
    {
        /// <summary>Whether the bars are shown.</summary>
        public bool Show = true;

        /// <summary>The key that shows and hides the bars.</summary>
        public VK ToggleKey = VK.F6;

        /// <summary>Where the bars are.</summary>
        public BarPlace Place = BarPlace.Bottom;

        /// <summary>A text in front of the numbers.</summary>
        public string Title = string.Empty;

        /// <summary>How the life bar looks.</summary>
        public BarLook Life = new() { Color = new Vector4(0.75f, 0.15f, 0.15f, 1f) };

        /// <summary>How the mana bar looks.</summary>
        public BarLook Mana = new() { Color = new Vector4(0.15f, 0.35f, 0.8f, 1f) };

        /// <summary>The colors for a low value. The first rule that fits counts.</summary>
        public List<LowRule> LowRules = [new LowRule(true, "Very low", 25, new Vector4(1f, 0.85f, 0.1f, 1f))];

        /// <summary>How far the bars are from the edge of the screen, in pixels.</summary>
        public int Distance = 180;
    }

    /// <summary>How one bar looks.</summary>
    public sealed class BarLook
    {
        /// <summary>Whether the bar is shown.</summary>
        public bool Show = true;

        /// <summary>The width in pixels.</summary>
        public int Width = 260;

        /// <summary>The height in pixels.</summary>
        public int Height = 18;

        /// <summary>The color of the full part.</summary>
        public Vector4 Color;

        /// <summary>How visible the empty part is, from 0 to 1.</summary>
        public float Background = 0.6f;
    }

    /// <summary>Another color for a bar below a percentage.</summary>
    /// <param name="On">Whether the rule is used.</param>
    /// <param name="Name">A name for the user.</param>
    /// <param name="Below">The percentage.</param>
    /// <param name="Color">The color.</param>
    public sealed record LowRule(bool On, string Name, int Below, Vector4 Color);
}
