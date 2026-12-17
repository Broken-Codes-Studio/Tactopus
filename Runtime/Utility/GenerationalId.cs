namespace Addons.Tactopus.Utility;

public readonly struct GenerationalId
{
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