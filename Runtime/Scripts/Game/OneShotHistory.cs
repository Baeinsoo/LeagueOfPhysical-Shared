namespace LOP
{
    /// <summary>
    /// 최근 32틱 동안 한 번만 누르는 입력(날갯짓·대시)을 눌렀는지를 비트로 접는다. 비트 i = (tick - i) 틱.
    /// 클라가 입력 패킷마다 실어 보낸다 — 커맨드 묶음이 통째로 유실돼도 "언제 눌렀나"는 다음 패킷이 전한다(spec 2026-12-14 §4.2).
    /// </summary>
    public static class OneShotHistory
    {
        public static uint Bits(GameFramework.Netcode.SequenceBuffer<InputCommand> history, long tick,
            System.Func<InputCommand, bool> pressed)
        {
            uint bits = 0;
            for (int i = 0; i < LateOneShotSystem.HistoryTicks; i++)
            {
                if (history.TryGet(tick - i, out var command) && command != null && pressed(command))
                {
                    bits |= 1u << i;
                }
            }
            return bits;
        }
    }
}
