using System.Collections.Generic;

namespace LOP
{
    /// <summary>한 번만 누르는 입력(날갯짓·대시) 하나가 서버에서 어떻게 끝났나.</summary>
    public enum OneShotOutcome
    {
        /// <summary>제 틱 커맨드에 실려 제때 왔다.</summary>
        OnTime,
        /// <summary>제 틱 커맨드는 유실됐지만 이력 비트로 알아 제 틱에 적용했다.</summary>
        BitRecovered,
        /// <summary>늦게 와서 도착 뒤 첫 틱에 적용했다.</summary>
        Rescued,
        /// <summary>허용 틱 수보다 늦었다(대시는 더 새 대시에 밀린 것도 여기).</summary>
        Expired,
        /// <summary>더 새 날갯짓이 같은 틱 이후에 적용돼 의미가 없어졌다 — 날갯짓은 세로 속도를 덮어쓴다.</summary>
        Superseded,
        /// <summary>원래 틱이나 지금 틱에 새가 날갯짓을 받을 수 없었다(기절·못 끊는 대시 중·완주·출발 전).</summary>
        Invalid,
        /// <summary>구제 적용이 꺼진 측정 판 — 켜져 있었다면 구제됐을 것.</summary>
        Dropped,
    }

    /// <summary>
    /// 한 종류(날갯짓 또는 대시)의 늦은 입력 장부. 이름은 원래 틱이다 — 한 틱에 많아야 하나라서.
    /// 서버가 채운다(<see cref="LateOneShotSystem"/>). 클라는 되감기 동안만 같은 규칙으로 잠깐 쓴다.
    /// </summary>
    public class OneShotLedger
    {
        /// <summary>알게 됐지만 아직 결론 안 난 이름(원래 틱).</summary>
        public SortedSet<long> Pending { get; } = new SortedSet<long>();

        /// <summary>결론 난 이름. 같은 날갯짓의 사본이 늦게 또 와도 다시 받지 않게 잠시 기억한다.</summary>
        public Dictionary<long, OneShotOutcome> Resolved { get; } = new Dictionary<long, OneShotOutcome>();

        /// <summary><see cref="OneShotOutcome"/> 순서의 누적 수.</summary>
        public int[] Counts { get; } = new int[System.Enum.GetValues(typeof(OneShotOutcome)).Length];

        /// <summary>구제(또는 측정 판의 Dropped)된 것의 늦음 틱 수 분포. 칸 = 늦은 틱 수.</summary>
        public int[] Lateness { get; } = new int[LateOneShotSystem.HistoryTicks + 1];

        /// <summary>
        /// 스냅샷에 싣는 결론 비트. 비트 i = 원래 틱 <c>tick - i</c>의 입력을 결론 냈다(무엇으로든).
        /// 클라는 이 비트가 없는 제 입력을 "서버가 아직 모른다"로 보고 되감을 때 다시 넣는다(spec 2026-12-14 §9).
        /// </summary>
        public uint SettledBits(long tick)
        {
            uint bits = 0;
            for (int i = 0; i < LateOneShotSystem.HistoryTicks; i++)
            {
                if (Resolved.ContainsKey(tick - i))
                {
                    bits |= 1u << i;
                }
            }
            return bits;
        }

        /// <summary>로그 한 줄용. 예: <c>onTime=40 bit=1 rescued=3 expired=0 superseded=1 invalid=0 dropped=0 late=3:2,5:1</c>.</summary>
        public string Summary()
        {
            var late = new System.Text.StringBuilder();
            for (int i = 0; i < Lateness.Length; i++)
            {
                if (Lateness[i] == 0) continue;
                if (late.Length > 0) late.Append(',');
                late.Append(i).Append(':').Append(Lateness[i]);
            }
            return $"onTime={Counts[(int)OneShotOutcome.OnTime]} bit={Counts[(int)OneShotOutcome.BitRecovered]} " +
                   $"rescued={Counts[(int)OneShotOutcome.Rescued]} expired={Counts[(int)OneShotOutcome.Expired]} " +
                   $"superseded={Counts[(int)OneShotOutcome.Superseded]} invalid={Counts[(int)OneShotOutcome.Invalid]} " +
                   $"dropped={Counts[(int)OneShotOutcome.Dropped]} late={late}";
        }
    }
}
