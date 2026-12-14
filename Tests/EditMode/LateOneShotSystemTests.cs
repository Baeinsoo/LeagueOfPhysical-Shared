using NUnit.Framework;

namespace LOP.Tests
{
    public class LateOneShotSystemTests
    {
        private LateOneShotSystem system;
        private InputBufferSystem bufferSystem;
        private InputBuffer buffer;
        private OneShotReadiness readiness;

        [SetUp]
        public void SetUp()
        {
            system = new LateOneShotSystem();
            bufferSystem = new InputBufferSystem();
            buffer = new InputBuffer { LateOneShotWindow = 10 };
            readiness = new OneShotReadiness();
            //  준비 기록은 최근 64틱만 남는다 — 시험이 보는 89~123틱 근처만 채운다.
            for (long t = 60; t < 124; t++)
            {
                readiness.Record(t, true, true);
            }
            buffer.Current = new InputCommand();
        }

        private int Flaps(OneShotOutcome outcome) => buffer.Flaps.Counts[(int)outcome];
        private int Dashes(OneShotOutcome outcome) => buffer.Dashes.Counts[(int)outcome];

        [Test]
        public void 제때_날갯짓은_그_틱에_OnTime()
        {
            buffer.Current = new InputCommand { Jump = true };
            system.Resolve(buffer, 100, readiness);

            Assert.IsTrue(buffer.Current.Jump);
            Assert.AreEqual(1, Flaps(OneShotOutcome.OnTime));
            Assert.AreEqual(0, Flaps(OneShotOutcome.Rescued));
        }

        [Test]
        public void 늦은_날갯짓은_다음_틱에_구제()
        {
            system.Note(buffer, 97, jump: true, dash: false, serverTick: 100);
            system.Resolve(buffer, 100, readiness);

            Assert.IsTrue(buffer.Current.Jump);
            Assert.AreEqual(1, Flaps(OneShotOutcome.Rescued));
            Assert.AreEqual(1, buffer.Flaps.Lateness[3]);
        }

        [Test]
        public void 정확히_10틱_늦음은_구제되고_11틱은_만료()
        {
            system.Note(buffer, 90, jump: true, dash: false, serverTick: 100);
            system.Resolve(buffer, 100, readiness);
            Assert.IsTrue(buffer.Current.Jump, "10틱 늦음은 허용 안");

            buffer.Current = new InputCommand();
            system.Note(buffer, 90, jump: true, dash: false, serverTick: 101);
            system.Resolve(buffer, 101, readiness);
            Assert.IsFalse(buffer.Current.Jump, "같은 이름은 이미 결론 났다");

            var other = new InputBuffer { LateOneShotWindow = 10, Current = new InputCommand() };
            system.Note(other, 89, jump: true, dash: false, serverTick: 100);
            system.Resolve(other, 100, readiness);
            Assert.IsFalse(other.Current.Jump);
            Assert.AreEqual(1, other.Flaps.Counts[(int)OneShotOutcome.Expired]);
        }

        [Test]
        public void 번호_거르기에_걸려도_구제()
        {
            //  더 새 커맨드(seq 5)를 이미 처리했다 — 옛 번호(seq 2) 커맨드는 버퍼가 받는 즉시 거부한다.
            bufferSystem.Enqueue(buffer, 99, new InputCommand { SequenceNumber = 5 });
            bufferSystem.Consume(buffer, 99);
            var late = new InputCommand { SequenceNumber = 2, Jump = true };
            Assert.IsFalse(bufferSystem.Enqueue(buffer, 96, late), "전제: 버퍼는 이 커맨드를 거부한다");

            system.Note(buffer, 96, late.Jump, late.Dash, serverTick: 100);
            buffer.Current = new InputCommand();
            system.Resolve(buffer, 100, readiness);

            Assert.IsTrue(buffer.Current.Jump);
            Assert.AreEqual(1, Flaps(OneShotOutcome.Rescued));
        }

        [Test]
        public void 이력비트로만_안_제틱_날갯짓은_BitRecovered()
        {
            system.NoteHistory(buffer, packetTick: 100, jumpBits: 0b1, dashBits: 0, serverTick: 99);
            system.Resolve(buffer, 100, readiness);

            Assert.IsTrue(buffer.Current.Jump);
            Assert.AreEqual(1, Flaps(OneShotOutcome.BitRecovered));
        }

        [Test]
        public void 이력비트의_자리는_패킷_틱에서_거꾸로_센다()
        {
            system.NoteHistory(buffer, packetTick: 100, jumpBits: 1u << 4, dashBits: 0, serverTick: 100);
            system.Resolve(buffer, 100, readiness);

            Assert.AreEqual(1, buffer.Flaps.Lateness[4], "비트 4 = 96틱");
        }

        [Test]
        public void 같은_날갯짓이_여러번_와도_한번만()
        {
            system.Note(buffer, 97, true, false, 100);
            system.Note(buffer, 97, true, false, 100);
            system.NoteHistory(buffer, 99, 1u << 2, 0, 100);
            system.Resolve(buffer, 100, readiness);
            Assert.IsTrue(buffer.Current.Jump);

            buffer.Current = new InputCommand();
            system.Note(buffer, 97, true, false, 101);
            system.NoteHistory(buffer, 101, 1u << 4, 0, 101);
            system.Resolve(buffer, 101, readiness);

            Assert.IsFalse(buffer.Current.Jump);
            Assert.AreEqual(1, Flaps(OneShotOutcome.Rescued));
        }

        [Test]
        public void 늦은_셋이_몰려오면_가장_새것_하나()
        {
            system.Note(buffer, 95, true, false, 100);
            system.Note(buffer, 96, true, false, 100);
            system.Note(buffer, 97, true, false, 100);
            system.Resolve(buffer, 100, readiness);

            Assert.IsTrue(buffer.Current.Jump);
            Assert.AreEqual(1, Flaps(OneShotOutcome.Rescued));
            Assert.AreEqual(1, buffer.Flaps.Lateness[3]);
            Assert.AreEqual(2, Flaps(OneShotOutcome.Superseded));

            buffer.Current = new InputCommand();
            system.Resolve(buffer, 101, readiness);
            Assert.IsFalse(buffer.Current.Jump, "다음 틱에 추가 날갯짓이 없다");
        }

        [Test]
        public void 제때_날갯짓이_있으면_늦은_것은_대체()
        {
            system.Note(buffer, 97, true, false, 100);
            buffer.Current = new InputCommand { Jump = true };
            system.Resolve(buffer, 100, readiness);

            Assert.AreEqual(1, Flaps(OneShotOutcome.OnTime));
            Assert.AreEqual(1, Flaps(OneShotOutcome.Superseded));
            Assert.AreEqual(0, Flaps(OneShotOutcome.Rescued));
        }

        [Test]
        public void 원래_틱에_못_받았으면_무효()
        {
            readiness.Record(97, false, false);
            system.Note(buffer, 97, true, false, 100);
            system.Resolve(buffer, 100, readiness);

            Assert.IsFalse(buffer.Current.Jump);
            Assert.AreEqual(1, Flaps(OneShotOutcome.Invalid));
        }

        [Test]
        public void 지금_못_받는_상태면_무효()
        {
            readiness.Record(99, false, false);
            system.Note(buffer, 97, true, false, 100);
            system.Resolve(buffer, 100, readiness);

            Assert.IsFalse(buffer.Current.Jump);
            Assert.AreEqual(1, Flaps(OneShotOutcome.Invalid));
        }

        [Test]
        public void 준비_기록이_없으면_무효()
        {
            system.Note(buffer, 97, true, false, 100);
            system.Resolve(buffer, 100, new OneShotReadiness());

            Assert.IsFalse(buffer.Current.Jump);
            Assert.AreEqual(1, Flaps(OneShotOutcome.Invalid));
        }

        [Test]
        public void 준비_기록_없음_null도_무효()
        {
            system.Note(buffer, 97, true, false, 100);
            system.Resolve(buffer, 100, null);

            Assert.IsFalse(buffer.Current.Jump);
            Assert.AreEqual(1, Flaps(OneShotOutcome.Invalid));
        }

        [Test]
        public void 적용_꺼짐이면_Dropped_로만_센다()
        {
            buffer.LateOneShotApply = false;
            system.Note(buffer, 97, true, false, 100);
            system.Resolve(buffer, 100, readiness);

            Assert.IsFalse(buffer.Current.Jump);
            Assert.AreEqual(1, Flaps(OneShotOutcome.Dropped));
            Assert.AreEqual(1, buffer.Flaps.Lateness[3]);
        }

        [Test]
        public void 적용_꺼짐이면_비트로만_안_제틱_날갯짓도_안_켠다()
        {
            //  측정 기준선은 main과 같은 동작이어야 한다 — main은 커맨드가 유실된 틱의 날갯짓을 모른다.
            buffer.LateOneShotApply = false;
            system.NoteHistory(buffer, packetTick: 100, jumpBits: 0b1, dashBits: 0, serverTick: 99);
            system.Resolve(buffer, 100, readiness);

            Assert.IsFalse(buffer.Current.Jump);
            Assert.AreEqual(0, Flaps(OneShotOutcome.BitRecovered));
            Assert.AreEqual(1, Flaps(OneShotOutcome.Dropped));
            Assert.AreEqual(1, buffer.Flaps.Lateness[0]);
        }

        [Test]
        public void 창이_0이면_커맨드를_안_바꾼다()
        {
            buffer.LateOneShotWindow = 0;
            var original = buffer.Current;
            system.Note(buffer, 97, true, false, 100);
            system.NoteHistory(buffer, 100, 0b1, 0b1, 100);
            system.Resolve(buffer, 100, readiness);

            Assert.AreSame(original, buffer.Current);
            Assert.IsFalse(buffer.Current.Jump);
            Assert.AreEqual(0, buffer.Flaps.Pending.Count);
            foreach (int c in buffer.Flaps.Counts) Assert.AreEqual(0, c);
        }

        [Test]
        public void 구제는_받은_커맨드를_안_고친다()
        {
            var received = new InputCommand { Horizontal = 0.5f };
            buffer.Current = received;
            system.Note(buffer, 97, true, false, 100);
            system.Resolve(buffer, 100, readiness);

            Assert.IsFalse(received.Jump);
            Assert.AreNotSame(received, buffer.Current);
            Assert.IsTrue(buffer.Current.Jump);
            Assert.AreEqual(0.5f, buffer.Current.Horizontal, "나머지 값은 그대로 복사된다");
        }

        [Test]
        public void 오래된_결론은_잊고_미래_33틱은_안_받는다()
        {
            system.Note(buffer, 133, true, false, 100);
            Assert.AreEqual(0, buffer.Flaps.Pending.Count, "33틱 앞은 안 받는다");
            system.Note(buffer, 132, true, false, 100);
            Assert.AreEqual(1, buffer.Flaps.Pending.Count, "32틱 앞은 받는다");

            system.Note(buffer, 97, true, false, 100);
            system.Resolve(buffer, 100, readiness);
            Assert.Greater(buffer.Flaps.Resolved.Count, 0);

            for (long t = 101; t <= 200; t++)
            {
                buffer.Current = new InputCommand();
                system.Resolve(buffer, t, readiness);
            }
            Assert.AreEqual(0, buffer.Flaps.Resolved.Count, "오래된 결론은 지운다");
            Assert.AreEqual(0, buffer.Flaps.Pending.Count);
        }

        [Test]
        public void 너무_오래된_이름은_처음부터_안_받는다()
        {
            system.Note(buffer, 60, true, false, 100);
            Assert.AreEqual(0, buffer.Flaps.Pending.Count);
        }

        [Test]
        public void 미래_틱_날갯짓은_제_틱에_처리된다()
        {
            system.Note(buffer, 102, true, false, 100);
            system.Resolve(buffer, 100, readiness);
            Assert.IsFalse(buffer.Current.Jump, "아직 그 틱이 아니다");

            buffer.Current = new InputCommand();
            system.Resolve(buffer, 101, readiness);
            Assert.IsFalse(buffer.Current.Jump);

            buffer.Current = new InputCommand();
            system.Resolve(buffer, 102, readiness);
            Assert.IsTrue(buffer.Current.Jump, "커맨드가 유실돼도 비트로 안 제 틱 날갯짓");
            Assert.AreEqual(1, Flaps(OneShotOutcome.BitRecovered));
        }

        [Test]
        public void 대시도_같은_규칙_나머지는_만료()
        {
            system.Note(buffer, 95, false, true, 100);
            system.Note(buffer, 97, false, true, 100);
            system.Resolve(buffer, 100, readiness);

            Assert.IsTrue(buffer.Current.Dash);
            Assert.IsFalse(buffer.Current.Jump);
            Assert.AreEqual(1, Dashes(OneShotOutcome.Rescued));
            Assert.AreEqual(1, Dashes(OneShotOutcome.Expired));
            Assert.AreEqual(0, Dashes(OneShotOutcome.Superseded));
        }

        [Test]
        public void 대시_준비는_날갯짓_준비와_따로다()
        {
            readiness.Record(97, flapReady: false, dashReady: true);
            system.Note(buffer, 97, true, true, 100);
            system.Resolve(buffer, 100, readiness);

            Assert.IsFalse(buffer.Current.Jump);
            Assert.IsTrue(buffer.Current.Dash);
        }

        [Test]
        public void 요약_한줄은_결론별_수와_늦음_분포를_적는다()
        {
            system.Note(buffer, 97, true, false, 100);
            system.Resolve(buffer, 100, readiness);

            Assert.AreEqual("onTime=0 bit=0 rescued=1 expired=0 superseded=0 invalid=0 dropped=0 late=3:1", buffer.Flaps.Summary());
        }
    }
}
