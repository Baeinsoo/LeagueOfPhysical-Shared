using GameFramework.Netcode;
using NUnit.Framework;

namespace LOP.Tests
{
    public class OneShotHistoryTests
    {
        private static SequenceBuffer<InputCommand> History(params (long tick, bool jump)[] entries)
        {
            var history = new SequenceBuffer<InputCommand>(128);
            foreach (var (tick, jump) in entries)
            {
                history.Record(tick, new InputCommand { Jump = jump });
            }
            return history;
        }

        [Test]
        public void 이번_틱과_5틱_전_날갯짓()
        {
            var history = History((95, true), (96, false), (100, true));

            uint bits = OneShotHistory.Bits(history, 100, c => c.Jump);

            Assert.AreEqual((1u << 0) | (1u << 5), bits);
        }

        [Test]
        public void 서른두틱_전은_안_실림()
        {
            var history = History((68, true), (69, true), (100, false));

            uint bits = OneShotHistory.Bits(history, 100, c => c.Jump);

            Assert.AreEqual(1u << 31, bits, "69 = 31틱 전까지만, 68은 빠진다");
        }

        [Test]
        public void 기록_없는_틱은_0()
        {
            Assert.AreEqual(0u, OneShotHistory.Bits(History(), 100, c => c.Jump));
        }
    }
}
