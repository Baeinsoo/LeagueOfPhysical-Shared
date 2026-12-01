using UnityEngine;

namespace LOP
{
    public enum StormBodyPartKind
    {
        IslandSlab, HouseBody, Roof, Barn, BoatHull, BoatCabin, Wall, RoofPiece, Floor, Sofa,
        Log, Trunk, Crown, RootBall, Tree, Hay, Chimney,
    }

    public enum StormBodyShape { None, Box, Capsule, Sphere, IslandMesh }

    /// <summary>
    /// 큰 물체 하나를 이루는 조각. 판정과 그림이 같은 도형을 쓴다 — 중심·회전은 물체 원점 기준.
    /// 상자=(x,y,z), 캡슐=(반지름, 전체 높이, 0) 로컬 Y축, 구=(반지름,0,0). 땅덩이는 <see cref="StormBodyShape.IslandMesh"/>라 중심·크기를 쓰지 않는다.
    /// <see cref="StormBodyShape.None"/>은 그림만 있고 판정이 없다.
    /// </summary>
    public struct StormBodyPart
    {
        public StormBodyPartKind Kind;
        public StormBodyShape Shape;
        public Vector3 Center;
        public Vector3 Size;
        public Quaternion Rotation;

        /// <summary>0xRRGGBB.</summary>
        public int Color;

        public StormBodyPart(StormBodyPartKind kind, StormBodyShape shape, Vector3 center, Vector3 size, Quaternion rotation, int color)
        {
            Kind = kind;
            Shape = shape;
            Center = center;
            Size = size;
            Rotation = rotation;
            Color = color;
        }
    }
}
