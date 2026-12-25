using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 맵 씬에 구워 두는 길의 높이 — 일정한 간격으로 잰 높이 목록이고, 사이는 곧게 잇는다.
    /// 열차와 비탈 광차(<see cref="FlappyPathMover"/>)가 이 길을 따라 달린다.
    /// </summary>
    public class FlappyRailPath : MonoBehaviour
    {
        public float StartX = 0f;
        /// <summary>높이를 잰 간격(m).</summary>
        public float Step = 0.5f;
        public float[] Heights = System.Array.Empty<float>();

        /// <summary>x에서의 높이. 길 밖에서는 가까운 끝의 높이.</summary>
        public float HeightAt(float x)
        {
            if (Heights == null || Heights.Length == 0)
            {
                return 0f;
            }
            float u = Step > 0f ? (x - StartX) / Step : 0f;
            if (u <= 0f)
            {
                return Heights[0];
            }
            int i = (int)u;
            if (i >= Heights.Length - 1)
            {
                return Heights[Heights.Length - 1];
            }
            return Heights[i] + (Heights[i + 1] - Heights[i]) * (u - i);
        }
    }
}
