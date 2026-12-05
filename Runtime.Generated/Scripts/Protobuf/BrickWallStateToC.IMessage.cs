using Google.Protobuf;
using LOP;

public sealed partial class BrickWallStateToC : GameFramework.IMessage
{
    public ushort messageId => MessageIds.BrickWallStateToC;

    public byte[] Serialize()
    {
        return this.ToByteArray();
    }

    public void Deserialize(byte[] data)
    {
        this.MergeFrom(data);
    }
}
