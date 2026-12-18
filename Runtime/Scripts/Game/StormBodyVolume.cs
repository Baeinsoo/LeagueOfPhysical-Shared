using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 태풍에 휩쓸려 도는 큰 물체. 자세는 <see cref="StormBodyMotion"/> 식이 틱으로 낸다.
    /// 코드로 세운 뒤 <see cref="ObstacleField"/>에 직접 넣는다(스스로 등록하지 않는다).
    /// </summary>
    [ExecuteAlways] // 편집 모드 시험에서도 OnDestroy가 불리게
    public class StormBodyVolume : MonoBehaviour, IPosedObstacle, IMovingPlatform
    {
        public StormBodyMotion Motion;

        /// <summary>판정과 그림이 함께 쓰는 조각들(물체 원점 기준).</summary>
        public StormBodyPart[] Parts;

        /// <summary>땅덩이 조각(<see cref="StormBodyShape.IslandMesh"/>)이 있을 때의 모양.</summary>
        public StormIslandShape? Island;

        /// <summary>위에 선 사람을 같이 옮길지.</summary>
        public bool Rideable = true;

        /// <summary>몸을 칠 때의 무게(kg) — <see cref="MovingImpact"/>.</summary>
        public float Mass = 400f;

        /// <summary>이 물체가 들어 있는 필드. 파괴될 때 스스로 빠진다(맵을 다시 로드하면 파괴된 참조가 남지 않게).</summary>
        public ObstacleField Field;

        private void OnDestroy() => Field?.Remove(this);

        public Matrix4x4 WorldAt(double tick) => Motion.WorldAt(tick);

        public bool TryGetPart(Collider hit, Vector3 feet, out Transform part)
        {
            part = transform;
            return true;
        }

        public Matrix4x4 PartWorldAt(Transform part, double tick) => WorldAt(tick);

        bool IMovingPlatform.Rideable => Rideable;

        float IMovingPlatform.ImpactMass => Mass;

        /// <summary>부모 없이 월드에 서 있다고 본다.</summary>
        public void Pose(double tick)
        {
            Matrix4x4 m = WorldAt(tick);
            transform.SetPositionAndRotation(m.GetPosition(), m.rotation);
        }
    }
}
