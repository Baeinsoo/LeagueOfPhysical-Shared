using NUnit.Framework;

namespace LOP.Tests
{
    /// <summary>2단계(spec 2026-12-14 §9) — 서버가 날갯짓마다 결론 냈는지 알리는 비트와, 클라가 그걸로 미결을 만드는 일.</summary>
    public class OneShotSettledTests
    {
        [Test]
        public void 결론_비트는_결론_난_원래_틱만_켠다()
        {
            var ledger = new OneShotLedger();
            ledger.Resolved[100] = OneShotOutcome.OnTime;
            ledger.Resolved[97] = OneShotOutcome.Rescued;
            ledger.Pending.Add(98);   // 알고만 있고 아직 결론 전 — 켜지 않는다

            uint bits = ledger.SettledBits(100);

            Assert.AreEqual((1u << 0) | (1u << 3), bits);
        }

        [Test]
        public void 결론_비트는_32틱_밖과_미래를_싣지_않는다()
        {
            var ledger = new OneShotLedger();
            ledger.Resolved[100 - LateOneShotSystem.HistoryTicks] = OneShotOutcome.OnTime;   // 비트 32 = 칸 밖
            ledger.Resolved[101] = OneShotOutcome.OnTime;                                     // 스냅보다 뒤
            ledger.Resolved[100 - 31] = OneShotOutcome.Expired;                               // 마지막 칸

            Assert.AreEqual(1u << 31, ledger.SettledBits(100));
        }

        [Test]
        public void 미결은_누른_것_중_결론_안_난_것만()
        {
            var system = new LateOneShotSystem();
            var buffer = new InputBuffer { LateOneShotWindow = 10 };
            //  101틱 기준: 비트 1 = 100틱, 비트 4 = 97틱. 97틱은 서버가 결론 냈다.
            uint jumpPressed = (1u << 1) | (1u << 4);
            uint jumpSettled = 1u << 4;
            uint dashPressed = 1u << 2;

            bool any = system.NoteUnsettled(buffer, 101, jumpPressed, jumpSettled, dashPressed, 0);

            Assert.IsTrue(any);
            CollectionAssert.AreEqual(new long[] { 100 }, buffer.Flaps.Pending);
            CollectionAssert.AreEqual(new long[] { 99 }, buffer.Dashes.Pending);
        }

        [Test]
        public void 미결_만들기는_앞의_장부를_비운다()
        {
            var system = new LateOneShotSystem();
            var buffer = new InputBuffer { LateOneShotWindow = 10 };
            buffer.Flaps.Pending.Add(50);
            buffer.Flaps.Resolved[100] = OneShotOutcome.OnTime;   // 이게 남으면 100틱 미결이 거부된다

            bool any = system.NoteUnsettled(buffer, 101, 1u << 1, 0, 0, 0);

            Assert.IsTrue(any);
            CollectionAssert.AreEqual(new long[] { 100 }, buffer.Flaps.Pending);
            Assert.AreEqual(0, buffer.Flaps.Resolved.Count);
        }

        [Test]
        public void 다_결론_났으면_미결_없음()
        {
            var system = new LateOneShotSystem();
            var buffer = new InputBuffer { LateOneShotWindow = 10 };

            Assert.IsFalse(system.NoteUnsettled(buffer, 101, 1u << 1, 1u << 1, 0, 0));
            Assert.AreEqual(0, buffer.Flaps.Pending.Count);
        }

        [Test]
        public void 창이_꺼진_몸은_미결을_만들지_않는다()
        {
            var system = new LateOneShotSystem();
            var buffer = new InputBuffer();

            Assert.IsFalse(system.NoteUnsettled(buffer, 101, 1u << 1, 0, 0, 0));
            Assert.AreEqual(0, buffer.Flaps.Pending.Count);
        }
    }
}
