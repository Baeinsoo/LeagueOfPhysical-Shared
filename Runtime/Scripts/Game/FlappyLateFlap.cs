namespace LOP
{
    /// <summary>
    /// 플래피의 늦은 날갯짓 살리기 설정 — 클·서가 같은 값을 읽어야 한다(spec 2026-12-14 §9.2).
    /// 서버만 끄고 클라가 계속 넣으면 측정 기준선이 어긋난다.
    /// </summary>
    public static class FlappyLateFlap
    {
        /// <summary>이만큼(틱) 늦은 날갯짓까지 살린다. 10틱 = 0.2초.</summary>
        public const int WindowTicks = 10;

        /// <summary>측정 판에서 "살리지 않으면 몇 개가 사라지나"를 재려고 에디터에서만 끌 수 있다(기본 켬).</summary>
        public static bool Apply()
        {
#if UNITY_EDITOR
            return UnityEditor.EditorPrefs.GetBool("LOP.Debug.LateFlapApply", true);
#else
            return true;
#endif
        }

        /// <summary>
        /// [측정용] 클라가 되감을 때 미결 날갯짓을 다시 넣나(2단계). 끄면 서버 구제만 하는 1단계와 같다 — 같은 지표로 둘을 비교하려고 둔다(기본 켬).
        /// </summary>
        public static bool ClientReplay()
        {
#if UNITY_EDITOR
            return UnityEditor.EditorPrefs.GetBool("LOP.Debug.LateFlapClientReplay", true);
#else
            return true;
#endif
        }
    }
}
