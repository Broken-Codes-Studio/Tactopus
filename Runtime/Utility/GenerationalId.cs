namespace Addons.Tactopus.Utility;

public readonly struct GenerationalId
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly uint Value;

    public GenerationalId(uint value)
    {
        this.Value = value;
    }

    public GenerationalId(ushort id, byte version)
    {
        Value = ((uint)version << 16) | id;
    }

    public ushort Id => (ushort)(Value & 0xFFFF);
    public byte Version => (byte)(Value >> 16);

    public bool IsValid => Value != 0;
}