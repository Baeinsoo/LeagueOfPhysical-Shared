using GameFramework;
using UnityEngine;
using VContainer;

namespace LOP
{
    /// <summary>
    /// 맵 씬에 놓는 여닫이 문 표시. 맵이 올라올 때 <see cref="DoorField"/>를 주입받아 스스로
    /// 등록한다.
    ///
    /// <para><see cref="LaserVolume"/>과 같은 이유로 <b>공용 패키지</b>에 있다: 맵 씬은 클라에서
    /// 굽고 서버가 읽는데, 스크립트가 한쪽에만 있으면 반대쪽에서 missing script가 되고 그 빈
    /// 컴포넌트가 씬 주입을 끊는다.</para>
    ///
    /// <para>각도를 <b>도(degree)</b>로 노출하는 것은 씬 인스펙터에서 사람이 읽고 고치기 때문이다.
    /// 라디안 변환은 <see cref="ToDoor"/>에서 한 번만 한다.</para>
    ///
    /// <para><b>이 트랜스폼 자체는 회전이 없어야 한다.</b> <see cref="Pose"/>가 계산하는 패널
    /// 오프셋은 <see cref="Door.AxisAngle"/>(월드 축 기준)로 이미 방향이 잡혀 있는데, 그 위에
    /// 부모(이 오브젝트)가 또 회전을 갖고 있으면 자식의 로컬 좌표가 다시 꺾여 어긋난다.</para>
    /// </summary>
    [SceneInjectMonoBehaviour]
    public class DoorVolume : MonoBehaviour, IMovingPlatform
    {
        /// <summary>위에 선 사람을 패널과 같이 옮길지(PhysX "탈 수 있음" 플래그에 해당). 기본 꺼짐 — 문은 열리면 발밑이 빠져 떨어지는 관문이다(사용자 10-10).</summary>
        //  켜면 빠른 판(초속 수십 m)에선 벽에 눌린 채 판 속도를 보고하고, 내릴 때 그 속도를 받는다 — 언리얼·고도의 기본 동작과 같다.
        //  열리면 떨어져야 하는 관문이면 끈다. 맵은 표(SkydiveCylinderLayout)에서 굽는 산출물이라 값도 표에서 정한다.
        public bool Rideable = false;

        /// <summary>덮는 폭의 절반(=구멍 반폭). 패널 하나는 이 값의 절반 길이다.</summary>
        public float HalfWidth = 5f;

        /// <summary>미끄러지는 방향과 직교하는 쪽 절반.</summary>
        public float HalfDepth = 5f;

        /// <summary>패널 두께(세로).</summary>
        public float Thickness = 0.5f;

        /// <summary>패널이 미끄러지는 방향(XZ 평면 각, 도). 이 오브젝트의 위치가 구멍 중심이다.</summary>
        public float AxisAngleDegrees = 0f;

        /// <summary>여닫힘 주기(틱). 0 이하면 항상 열려 있다.</summary>
        public int Period = 0;

        public int OpenTicks = 0;

        /// <summary>여닫는 데 걸리는 틱. 이 움직임 자체가 예고다.</summary>
        public int MoveTicks = 0;

        public int Phase = 0;

        /// <summary>구멍 왼쪽을 덮는 패널.</summary>
        public Transform PanelA;

        /// <summary>구멍 오른쪽을 덮는 패널.</summary>
        public Transform PanelB;

        /// <summary>
        /// 패널 상자를 놓을 회전. <b>그리는 상자(기즈모·콜라이더)와 판정이 보는 상자를 같은
        /// 방향으로 묶는 한 곳</b>이다 — 두 곳에서 각각 각도를 만들면 부호 하나로 갈린다.
        ///
        /// <para>부호가 음수인 이유: 유니티의 Y 회전은 로컬 +X를 <c>(cos θ, 0, −sin θ)</c>로 보내는데
        /// <see cref="DoorGeometry.PanelCenter"/>가 패널을 미는 방향은 <c>(cos θ, 0, +sin θ)</c>라
        /// 서로 반대다. 90°의 배수에서는 상자가 자기 자신으로 겹쳐 티가 안 나므로, 이 관계는
        /// 90°가 아닌 각으로 재야 증명된다(<c>DoorPanelRotationTests</c>).</para>
        /// </summary>
        public static Quaternion PanelRotation(float axisAngleDegrees)
            => Quaternion.Euler(0f, -axisAngleDegrees, 0f);

        public Door ToDoor() => new Door(
            transform.position.ToNumerics(),
            HalfWidth, HalfDepth, Thickness,
            AxisAngleDegrees * Mathf.Deg2Rad,
            Period, OpenTicks, MoveTicks, Phase);

        public bool TryGetPart(Collider hit, Vector3 feet, out Transform part)
        {
            //  이음매에서 콜라이더가 어느 패널을 답하든, 발이 축의 어느 쪽인지로 고른다(클·서가 같은 패널).
            Door door = ToDoor();
            float openness = DoorGeometry.Openness(door, 0);
            System.Numerics.Vector3 a = DoorGeometry.PanelCenter(door, 0, openness);
            System.Numerics.Vector3 b = DoorGeometry.PanelCenter(door, 1, openness);
            Vector3 axis = (b - a).ToUnity();
            axis.y = 0f;
            Vector3 center = transform.position;
            bool sideB = axis.sqrMagnitude > 1e-8f && Vector3.Dot(feet - center, axis) > 0f;
            part = sideB ? PanelB : PanelA;
            return part != null;
        }

        public Matrix4x4 PartWorldAt(Transform part, double tick)
        {
            Door door = ToDoor();
            int index = part == PanelB ? 1 : 0;
            Vector3 local = (DoorGeometry.PanelCenter(door, index, DoorGeometry.Openness(door, tick)) - door.Center).ToUnity();
            return transform.localToWorldMatrix * Matrix4x4.TRS(local, part.localRotation, part.localScale);
        }

        bool IMovingPlatform.Rideable => Rideable;

        //  문은 충돌 규칙 대신 끼임 규칙(눌리면 쓰러짐)이 맡는다 — 둘이 겹치면 같은 순간 두 번 벌을 준다.
        float IMovingPlatform.ImpactMass => 0f;

        /// <summary>
        /// 이 틱의 열림 정도로 두 패널의 로컬 위치를 세팅한다. <see cref="DoorGeometry.PanelCenter"/>가
        /// 돌려주는 값은 <see cref="Door.Center"/>가 더해진 <b>월드</b> 좌표라서, 자식의 로컬 좌표엔
        /// 그 중심을 뺀 오프셋만 넣는다.
        /// </summary>
        public void Pose(double tick)
        {
            Door door = ToDoor();
            float openness = DoorGeometry.Openness(door, tick);

            SetPanel(PanelA, 0, door, openness);
            SetPanel(PanelB, 1, door, openness);
        }

        private static void SetPanel(Transform panel, int index, in Door door, float openness)
        {
            if (panel == null)
            {
                return; // 굽기 전 씬이나 테스트엔 패널이 없을 수 있다 — 조용히 건너뛴다.
            }

            System.Numerics.Vector3 center = DoorGeometry.PanelCenter(door, index, openness);
            panel.localPosition = (center - door.Center).ToUnity();
        }

        private DoorField field;

        [Inject]
        public void Construct(DoorField field)
        {
            this.field = field;
            field.Add(this);
        }

        private void OnDestroy() => Unregister();

        // 해제를 OnDestroy 밖으로 뺀 이유: OnDestroy는 Play 모드에서만 불려서(LaserVolume과
        // 같은 이유로 [ExecuteAlways]를 안 붙였다) EditMode 테스트가 이 로직을 볼 수 없다.
        // 여기 따로 빼 두면 검사 못 하는 부분이 위 OnDestroy 한 줄로 줄어든다.
        //
        // 라운드가 여러 판이면 맵을 다시 로드한다 — 안 빼면 문이 두 배가 된다.
        // (DoorVolume은 그 자체가 참조라서, Laser처럼 등록값을 따로 들고 있을 필요가 없다.)
        // 두 번 불러도 안전하다 — DoorField.Remove는 없는 항목에도 no-op이라 별도 가드가 필요 없다.
        public void Unregister()
        {
            if (field != null)
            {
                field.Remove(this);
            }
        }

        // 배치가 곧 판정이다. 씬 뷰에서 문이 덮는 범위가 보여야 한다.
        // (LaserVolume.OnDrawGizmos와 같은 이유·같은 자리에 둔다.)
        private void OnDrawGizmos()
        {
            Door door = ToDoor();

            Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.9f);
            DrawPanel(door, 0, 0f); // 완전히 닫힌 자세
            DrawPanel(door, 1, 0f);

            Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.25f);
            DrawPanel(door, 0, 1f); // 완전히 열린 자세
            DrawPanel(door, 1, 1f);
        }

        private static void DrawPanel(in Door door, int index, float openness)
        {
            System.Numerics.Vector3 center = DoorGeometry.PanelCenter(door, index, openness);
            Vector3 size = new Vector3(door.HalfWidth, door.Thickness, door.HalfDepth * 2f);

            //  판정 상자는 미끄러지는 축(AxisAngle)만큼 돌아가 있다. 그 회전을 안 걸고 그리면
            //  각진 문에서 그림과 판정이 갈린다 — "배치가 곧 판정이다"가 거짓이 되는 자리다.
            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(center.ToUnity(),
                                          PanelRotation(AxisAngleDegreesOf(door)),
                                          Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, size);
            Gizmos.matrix = previous;
        }

        private static float AxisAngleDegreesOf(in Door door) => door.AxisAngle * Mathf.Rad2Deg;
    }
}
