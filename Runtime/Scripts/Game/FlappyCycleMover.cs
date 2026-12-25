using GameFramework;
using UnityEngine;
using VContainer;

namespace LOP
{
    /// <summary>
    /// 맵 씬에 놓는 "박자대로 오르내리는 것" 표시 — 꺼지는 발판, 추락 승강기, 덮치는 굴착기. <see cref="Body"/>의 높이는 표를 따라가고
    /// <see cref="Wheels"/>는 같이 돈다. <see cref="FlappyLift"/>와 같은 이유로 공용 패키지에 있고, 맵이 올라올 때
    /// <see cref="FlappyCycleMoverField"/>에 스스로 등록한다. <b>Update()가 없다</b>: 자세는 필드가 매 틱 대입한다.
    /// </summary>
    [ExecuteAlways]
    [SceneInjectMonoBehaviour]
    public class FlappyCycleMover : MonoBehaviour
    {
        /// <summary>한 박자(초). 틱(0.02초)의 배수로 둔다 — 통과 검사가 박자를 틱으로 훑는다.</summary>
        public float Period = 4f;
        /// <summary>0틱이 박자 안의 몇 초째인가.</summary>
        public float PhaseSeconds = 0f;
        /// <summary>(박자 안의 시각(초), 높이(m)) — 시각 오름차순.</summary>
        public Vector2[] Keys = System.Array.Empty<Vector2>();
        /// <summary>오르내리는 묶음. 구운 자리가 localPosition.y = 0이다.</summary>
        public Transform Body;
        /// <summary>제자리에서 도는 바퀴들과, 짝이 되는 빠르기(도/초, 양수 = 반시계).</summary>
        public Transform[] Wheels = System.Array.Empty<Transform>();
        public float[] WheelSpeeds = System.Array.Empty<float>();
        /// <summary>같은 모양으로 되돌아오는 데 걸리는 시간(초) — 이빨이 7개인 바퀴는 1/7바퀴면 같다. 통과 검사만 읽는다.</summary>
        public float WheelRepeatSeconds = 0f;
        /// <summary>
        /// 땅처럼 막는가. 켜면 기절한 새도 막고 밀어 올린다(셔터와 같음) — 넓은 발판은 통과시키면 그 속을 무적으로 계속 날 수 있다.
        /// 끄면 낙석처럼 기절한 새가 통과한다.
        /// </summary>
        public bool Solid = false;

        private FlappyCycleMoverField field;

        [Inject]
        public void Construct(FlappyCycleMoverField field)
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
