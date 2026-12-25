using Google.Protobuf;
using LOP;

public sealed partial class PalmTrainingStateToC : GameFramework.IMessage
{
    public ushort messageId => MessageIds.PalmTrainingStateToC;

    public byte[] Serialize()
    {
        return this.ToByteArray();
    }

    public void Deserialize(byte[] data)
    {
        this.MergeFrom(data);
    }
}
