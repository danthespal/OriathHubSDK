namespace OriathHub.Plugins.SampleCustomMemory
{
    using OriathHub.RemoteObjects;
    using System;

    /// <summary>
    ///     An object of the game that belongs to no entity, or that you found through a pointer. The plugin sets
    ///     <see cref="RemoteObjectBase.Address"/>; that reads it. An address of zero clears it.
    /// </summary>
    internal sealed class ComponentHeader : RemoteObjectBase
    {
        /// <summary>Creates the object without an address. The plugin sets it later.</summary>
        public ComponentHeader()
            : base(IntPtr.Zero, forceUpdate: true) // forceUpdate: read again when the same address is set again.
        {
        }

        /// <summary>Gets the two pointers at the beginning of the object, or nothing when they were not read.</summary>
        public IntPtr[] Pointers { get; private set; } = [];

        /// <inheritdoc/>
        protected override void UpdateData(bool hasAddressChanged) =>
            this.Pointers = Core.Process.ReadMemoryArray<IntPtr>(this.Address, 2, out var pointers) ? pointers : [];

        /// <inheritdoc/>
        protected override void CleanUpData() => this.Pointers = [];
    }
}
