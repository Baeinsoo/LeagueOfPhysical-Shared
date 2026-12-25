using GameFramework;
using UnityEngine;
using VContainer;

namespace LOP
{
    /// <summary>
    /// 맵 씬에 놓는 "길을 따라 달리는 것" 표시 — 폭주 열차의 칸, 비탈의 광차. 길(<see cref="Path"/>)의 높이를 따라가고,
    /// 되풀이 구간 끝에 닿으면 반대쪽 끝에서 다시 나온다(그 자리는 바위 속이라 안 보인다). 맵이 올라올 때
    /// <see cref="FlappyPathMoverField"/>에 스스로 등록한다. <b>Update()가 없다</b>: 자세는 필드가 매 틱 대입한다.
    /// </summary>
    [ExecuteAlways]
    [SceneInjectMonoBehaviour]
    public class FlappyPathMover : MonoBehaviour
    {
        public FlappyRailPath Path;
        public float StartX;
        public float LoopLength = 100f;
        /// <summary>0틱일 때 StartX에서 떨어진 거리(m).</summary>
        public float Offset;
        /// <summary>m/s. 음수면 왼쪽(선수와 마주 보는 쪽)으로 달린다.</summary>
        public float Speed = 9f;
        /// <summary>앞뒤 바퀴가 가운데에서 떨어진 거리(m). 두 바퀴가 길에 닿게 기울어진다. 0이면 늘 똑바로 선다.</summary>
        public float Axle;
        /// <summary>전체 무늬가 같은 모양으로 되돌아오는 시간(초). 통과 검사만 읽는다.</summary>
        public float PatternSeconds = 3f;

        [Header("꼬리 바람 — 이 칸 뒤를 따라 날면 빨라진다")]
        public bool TailWind;
        /// <summary>칸 가운데에서 뒤끝까지(m).</summary>
        public float RearOffset = 1.5f;
        /// <summary>칸 뒤끝이 이 x 범위에 있을 때만 바람이 분다.</summary>
        public float WindFromX, WindToX;

        private FlappyPathMoverField field;

        [Inject]
        public void Construct(FlappyPathMoverField field)
        {
            this.field = field;
            field.Add(this);
        }

        private void OnDestroy()
        {
            if (field != null)
            {
                field.Remove(this);
            }
        }
    }
}
