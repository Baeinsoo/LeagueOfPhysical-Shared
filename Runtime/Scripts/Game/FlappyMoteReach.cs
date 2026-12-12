namespace LOP
{
    /// <summary>
    /// 빛 알갱이에 닿는 거리 — 몸통 원과 기수 머리 원을 따로 잰다(spec 2026-12-10 §2.1).
    /// <see cref="Head"/>가 0이면 머리 없음: 예전처럼 몸통 띠 하나다.
    /// </summary>
    public readonly struct FlappyMoteReach
    {
        /// <summary>몸통 중심과의 높이 차가 이 안이면 먹는다(몸통 반지름 + 알갱이 닿는 거리).</summary>
        public readonly float Body;
        public readonly float HeadUp;
        public readonly float HeadBack;
        /// <summary>머리 중심과의 높이 차가 이 안이면 먹는다(머리 반지름 + 알갱이 닿는 거리). 0이면 머리 없음.</summary>
        public readonly float Head;

        public FlappyMoteReach(float body, float headUp, float headBack, float head)
        {
            Body = body;
            HeadUp = headUp;
            HeadBack = headBack;
            Head = head;
        }

        public static FlappyMoteReach BodyOnly(float body) => new FlappyMoteReach(body, 0f, 0f, 0f);

        /// <summary>몸통 반지름·머리·알갱이 닿는 거리로 만든다. 시뮬과 화면이 같은 식을 쓴다.</summary>
        public static FlappyMoteReach For(float bodyRadius, FlappyHead head, float moteReach)
            => head.Exists
                ? new FlappyMoteReach(bodyRadius + moteReach, head.Offset.y, -head.Offset.x, head.Radius + moteReach)
                : BodyOnly(bodyRadius + moteReach);
    }
}
