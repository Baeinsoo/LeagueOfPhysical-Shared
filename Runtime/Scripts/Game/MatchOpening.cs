using System;

namespace LOP
{
    /// <summary>
    /// 전원이 준비된 뒤 출발까지의 시간(50Hz 틱). 앞은 선수 소개, 뒤 3초는 3·2·1이다.
    /// 서버는 이 값으로 출발 틱을 정하고 클라는 출발 틱에서 거꾸로 세어 소개를 시작한다 — 둘이 같은 값을 봐야 한다.
    /// </summary>
    public static class MatchOpening
    {
        public const long CountdownTicks = 150;

        //  소개가 없거나 짧아도 한 박자는 쉰다. 늦게 들어온 사람은 준비되자마자 출발선이 그어져,
        //  이 여유가 없으면 화면을 보자마자 "3"을 맞는다.
        public const long MinIntroTicks = 100;

        /// <summary>첫 쌍 앞까지 카메라가 들어오는 시간.</summary>
        public const long EnterTicks = 15;

        /// <summary>두 명씩 나란히 소개한다. 홀수면 마지막 한 명은 혼자 선다.</summary>
        public const long TicksPerPair = 75;

        public static int PairCount(int playerCount) => (playerCount + 1) / 2;

        /// <summary>선수 소개 자리가 마련된 종목인가 — 활쏘기(5)부터 브레인 러시(14)까지. 새 종목은 자리를 마련한 뒤 넣는다.</summary>
        public static bool HasLineup(int gameModeId) => gameModeId >= 5 && gameModeId <= 14;

        public static long IntroTicks(int gameModeId, int playerCount) => HasLineup(gameModeId)
            ? Math.Max(MinIntroTicks, EnterTicks + TicksPerPair * PairCount(playerCount))
            : MinIntroTicks;

        public static long LeadTicks(int gameModeId, int playerCount) => IntroTicks(gameModeId, playerCount) + CountdownTicks;
    }
}
