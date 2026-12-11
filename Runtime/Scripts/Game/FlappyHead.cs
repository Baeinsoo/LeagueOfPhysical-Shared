using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 새 위에 탄 기수의 머리 판정 원. 몸통 원 바로 위 고정 자리에 있고, 그림이 숙이거나 젖혀도 따라 기울지 않는다.
    /// <see cref="Radius"/>가 0이면 머리가 없다 — 판정은 몸통 하나뿐인 예전 그대로다.
    /// </summary>
    public readonly struct FlappyHead
    {
        public static readonly FlappyHead None = default;

        public readonly float Radius;
        /// <summary>몸통 중심에서 머리 중심까지 위로(m).</summary>
        public readonly float Up;
        /// <summary>몸통 중심에서 머리 중심까지 뒤로(m). 진행 방향(+x)의 반대.</summary>
        public readonly float Back;

        public FlappyHead(float radius, float up, float back)
        {
            Radius = radius;
            Up = up;
            Back = back;
        }

        public bool Exists => Radius > 0f;

        public Vector3 CenterFrom(Vector3 bodyCenter) => bodyCenter + new Vector3(-Back, Up, 0f);
    }

    /// <summary>새 엔티티에 붙는 머리 모양. 크리에이터가 <see cref="FlappyBodyShape.HeadFor"/>로 만들어 붙인다.</summary>
    public sealed class FlappyHeadShape : GameFramework.World.Component
    {
        public FlappyHead Head { get; }

        public FlappyHeadShape(FlappyHead head)
        {
            Head = head;
        }
    }
}
