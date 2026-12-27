using GameFramework.World;

namespace LOP
{
    /// <summary>
    /// 틱마다 "이 새가 그 틱에 날갯짓·대시를 받을 수 있었나"를 기억한다(최근 64틱).
    /// 서버가 늦게 온 입력을 살릴지 정할 때 본다 — 원래 틱에 어차피 무시됐을 입력을 나중에 살리면
    /// 클라 예측에 없던 날갯짓이 생긴다. 월드가 매 틱 쓴다. 되감기 대상이 아니다(읽기 전용 기록).
    /// </summary>
    public class OneShotReadiness : Component
    {
        private const int Capacity = 64;

        private readonly long[] ticks = new long[Capacity];
        private readonly bool[] flap = new bool[Capacity];
        private readonly bool[] dash = new bool[Capacity];
        private readonly bool[] dashAfterFlap = new bool[Capacity];
        private readonly bool[] fire = new bool[Capacity];

        /// <summary>대시를 시작하고 이만큼(틱) 지나야 날갯짓이 대시를 끊는다. 월드가 채운다.</summary>
        public int DashGuardTicks { get; set; }

        public OneShotReadiness()
        {
            for (int i = 0; i < Capacity; i++)
            {
                ticks[i] = long.MinValue;
            }
        }

        public void Record(long tick, bool flapReady, bool dashReady, bool dashAfterFlapReady = false)
        {
            int i = Slot(tick);
            ticks[i] = tick;
            flap[i] = flapReady;
            dash[i] = dashReady;
            dashAfterFlap[i] = dashAfterFlapReady;
            fire[i] = false;
        }

        /// <summary>발사만 있는 모드(넉백)용.</summary>
        public void RecordFire(long tick, bool fireReady)
        {
            Record(tick, false, false);
            fire[Slot(tick)] = fireReady;
        }

        public bool FireReady(long tick)
        {
            int i = Slot(tick);
            return ticks[i] == tick && fire[i];
        }

        /// <summary>기록이 없거나 덮여 낡은 틱이면 false.</summary>
        public bool FlapReady(long tick)
        {
            int i = Slot(tick);
            return ticks[i] == tick && flap[i];
        }

        public bool DashReady(long tick)
        {
            int i = Slot(tick);
            return ticks[i] == tick && dash[i];
        }

        /// <summary>대시 중이라 못 받았지만, 날갯짓으로 먼저 끊었다면 새 대시를 받을 수 있었던 틱인가.</summary>
        public bool DashAfterFlapReady(long tick)
        {
            int i = Slot(tick);
            return ticks[i] == tick && dashAfterFlap[i];
        }

        private static int Slot(long tick) => (int)(((tick % Capacity) + Capacity) % Capacity);
    }
}
