namespace LOP.TriGrab.Brick
{
    /// <summary>
    /// 입력의 조준 각도(AimYaw)에 "어느 쪽"과 "무슨 문제를 보고"를 함께 싣는다. 쪽은 90도씩, 문제는 한 바퀴(360도)씩.
    /// 앞의 한 방이 오다 사라지면 서버는 한 문제 뒤에 있다 — 문제 번호가 없으면 다음 정답이 엉뚱한 문제의 오답이 되어 기절한다.
    /// </summary>
    public static class BrickAim
    {
        /// <summary>문제를 따지지 않는다.</summary>
        public const int AnyQuestion = -1;

        /// <summary>몇 번째로 받은 문제인가와 층. 둘 다 같아야 같은 문제다.</summary>
        public static int QuestionOf(BrickPlayer p) => (p.Hits + p.Miss) * 64 + p.Idx;

        public static float Yaw(int dir, int question) => dir * 90f + question * 360f;

        public static int DirOf(float yaw) => Quarter(yaw) & 3;

        public static int QuestionOf(float yaw) => Quarter(yaw) >> 2;

        static int Quarter(float yaw) => (int)System.Math.Round(yaw / 90f);
    }
}
