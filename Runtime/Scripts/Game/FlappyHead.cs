using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 새 위에 탄 기수의 머리 판정 원. 몸통 중심 위(<see cref="Up"/>)·뒤(<see cref="Back"/>) 자리를 새의 기울기(<see cref="Tilt"/>)만큼
    /// 몸통 중심을 축으로 돌린 곳에 있다 — 그림의 새·기수도 같은 각도로 기운다(spec 2026-12-10 §1.1).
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
        /// <summary>새의 기울기(도). 부리 위가 +, 머리는 몸통 중심을 축으로 반시계로 돈다.</summary>
        public readonly float Tilt;

        public FlappyHead(float radius, float up, float back, float tilt = 0f)
        {
            Radius = radius;
            Up = up;
            Back = back;
            Tilt = tilt;
        }

        public bool Exists => Radius > 0f;

        public FlappyHead Tilted(float degrees) => new FlappyHead(Radius, Up, Back, degrees);

        /// <summary>몸통 중심에서 머리 중심까지(월드 축, z 0).</summary>
        public Vector3 Offset
        {
            get
            {
                float a = Tilt * Mathf.Deg2Rad;
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                return new Vector3(-Back * cos - Up * sin, -Back * sin + Up * cos, 0f);
            }
        }

        public Vector3 CenterFrom(Vector3 bodyCenter) => bodyCenter + Offset;
    }

    /// <summary>새 엔티티에 붙는 머리 모양. 크리에이터가 <see cref="FlappyBodyShape.HeadFor"/>로 만들어 붙인다.</summary>
    public sealed class FlappyHeadShape : GameFramework.World.Component
    {
        public FlappyHead Head { get; }

        /// <summary>새의 기울기(도) — 시뮬 상태. <see cref="FlappyWorld"/>가 틱마다 따라가게 하고 되감기 저장·복원에 든다.</summary>
        public float TiltDegrees { get; set; }

        public FlappyHeadShape(FlappyHead head)
        {
            Head = head;
        }
    }
}
