namespace OriathHub.Plugins.SampleCustomMemory
{
    using OriathHub.RemoteObjects.Components;
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    ///     A component that the SDK has no class for. The name of the class has to be the name that the game uses:
    ///     here <c>WorldItem</c>, which every item on the ground has. Memory Lab shows the names.
    ///     Then <c>entity.TryGetComponent&lt;WorldItem&gt;(...)</c> works like for any other component.
    /// </summary>
    public sealed class WorldItem : ComponentBase
    {
        /// <summary>Creates the component. OriathHub calls this, so it has to be public and take only the address.</summary>
        /// <param name="address">where the component is in the memory of the game.</param>
        public WorldItem(IntPtr address)
            : base(address)
        {
        }

        /// <summary>Gets the address of the entity that the component belongs to.</summary>
        public IntPtr Owner { get; private set; }

        /// <summary>Runs when the component has to be read again. Read everything once, and keep it in properties.</summary>
        /// <inheritdoc/>
        protected override void UpdateData(bool hasAddressChanged)
        {
            // The base class reads what it needs for IsParentValid.
            base.UpdateData(hasAddressChanged);

            // False means that the read failed. Then keep the old value instead of using zeros.
            if (Core.Process.ReadMemory<Layout>(this.Address, out var data))
            {
                this.Owner = data.Owner;
            }
        }

        /// <summary>Runs when the address becomes zero.</summary>
        protected override void CleanUpData()
        {
            base.CleanUpData();
            this.Owner = IntPtr.Zero;
        }

        /// <summary>
        ///     What is where in the component. Only add the fields you need, at the offsets you found. All components
        ///     begin with these 16 bytes; the owner is at 8. A game patch can move everything after that.
        /// </summary>
        [StructLayout(LayoutKind.Explicit, Pack = 1)]
        private struct Layout
        {
            [FieldOffset(0x08)] public IntPtr Owner;
        }
    }
}
