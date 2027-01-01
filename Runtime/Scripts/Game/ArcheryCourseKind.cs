namespace LOP
{
    /// <summary>
    /// 이 맵의 과녁이 어떻게 뜨는가. <b>맵이 값으로 고른다</b>(<c>TbArcheryConfig.course_kind</c>) —
    /// 코드가 맵 이름을 알지 않게 하려는 것이다.
    /// </summary>
    public enum ArcheryCourseKind
    {
        /// <summary>묶음이 주기적으로 솟는다(원형 맵). 웨이브마다 난수를 여러 번 쓴다.</summary>
        Wave = 0,

        /// <summary>정해진 순서대로 거리별 과녁이 선다(사거리 맵). 난수는 판 시작에 한 번뿐이다.</summary>
        Range = 1,

        /// <summary>한 발 승부. 모두 레인 0에서 공유 과녁 하나에 라운드마다 한 발. 순서는 데이터 그대로.</summary>
        ShootOff = 2,

        /// <summary>
        /// 투석기 사냥. 모두 레인 0 사대에 나란히 서고, 3.6초마다 날아오르는 표적을 먼저 맞힌 사람이 가져간다.
        /// 무리마다 씨앗으로 표적을 뽑는다(<see cref="ArcheryCatapultGenerator"/>).
        /// </summary>
        Catapult = 3,

        /// <summary>한 발 승부와 같은 절벽·발판에서 저마다 자기 과녁에 세 발씩 쏘고 합계로 겨룬다.</summary>
        SetLanes = 4,
    }

    public static class ArcheryCourseKindRules
    {
        /// <summary>절벽 양궁인가 — 한 과녁에 한 발이든, 자기 과녁에 세 발이든.</summary>
        public static bool IsShootOff(this ArcheryCourseKind kind)
            => kind == ArcheryCourseKind.ShootOff || kind == ArcheryCourseKind.SetLanes;
    }
}
