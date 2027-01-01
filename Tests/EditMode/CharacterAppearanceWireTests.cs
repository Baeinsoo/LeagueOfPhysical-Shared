using Google.Protobuf;
using NUnit.Framework;

namespace LOP.Tests
{
    public class CharacterAppearanceWireTests
    {
        //  칸마다 다른 값이라 하나라도 빠지거나 뒤바뀌면 걸린다.
        private static readonly CharacterAppearance All = new CharacterAppearance(104, 203, 2, 301, 401, 502);

        [Test]
        public void 메시지로_보냈다_받으면_여섯_칸이_그대로다()
        {
            var bytes = CharacterAppearanceWire.ToInfo(All).ToByteArray();

            Assert.AreEqual(All, CharacterAppearanceWire.FromInfo(CharacterAppearanceInfo.Parser.ParseFrom(bytes)));
        }

        [Test]
        public void 칸이_없으면_모두_0() => Assert.AreEqual(default(CharacterAppearance), CharacterAppearanceWire.FromInfo(null));

        [Test]
        public void 한_칸만_달라도_다른_외형이다()
        {
            Assert.AreNotEqual(All, new CharacterAppearance(104, 203, 2, 0, 401, 502));
            Assert.AreNotEqual(All, new CharacterAppearance(104, 203, 2, 301, 0, 502));
            Assert.AreNotEqual(All, new CharacterAppearance(104, 203, 2, 301, 401, 0));
        }
    }
}
