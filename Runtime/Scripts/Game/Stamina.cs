namespace LOP
{
    /// <summary>
    /// 한 판 동안 쓸 수 있는 활공 총량. 패러세일만 이걸 먹고, 자유낙하는 공짜다.
    /// </summary>
    public class Stamina : GameFramework.World.Component
    {
        public float Current;

        /// <summary>
        /// 탈진 — 바닥난 뒤 아직 다시 펼 만큼 안 찼나. 이 동안은 잔고가 있어도 패러세일을 못 펴고 고리가 빨강이다.
        /// 활공으로 바닥나면 켜지고, 땅에서 최대치의 30%(StaminaSystem.GlideUnlockRatio)가 차거나
        /// 되살아나기·결승으로 한 번에 채워지면 꺼진다.
        /// </summary>
        public bool Exhausted;

        /// <summary>잔고 0에서의 "마지막 한 번" 펼침을 이미 썼나.</summary>
        public bool EmergencyUsed;

        /// <summary>그 마지막 펼침이 끝나기까지 남은 시간(초). 0이면 비상 상태가 아니다.</summary>
        public float EmergencyRemaining;
    }
}
