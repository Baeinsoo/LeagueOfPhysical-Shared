using System;

namespace LOP
{
    /// <summary>
    /// 캐릭터 외형 — 피부·머리는 마스터데이터 TbAppearanceColor의 번호, 몸은 캐릭터 번호(1 소년, 2 소녀). 계정 데이터라 판이 바뀌어도 같다.
    /// 0은 "모름"(옛 서버·로비 실패)이고, 그리는 쪽이 기본값으로 바꾼다.
    /// 얼굴형·눈코입·머리 모양은 마스터데이터 TbAppearancePart의 번호이고, 0은 "그 몸의 원래 것"이다.
    /// </summary>
    public readonly struct CharacterAppearance : IEquatable<CharacterAppearance>
    {
        public int SkinColorId { get; }
        public int HairColorId { get; }
        public int BodyStyleId { get; }
        public int HeadShapeId { get; }
        public int FaceStyleId { get; }
        public int HairStyleId { get; }

        public CharacterAppearance(int skinColorId, int hairColorId, int bodyStyleId = 0, int headShapeId = 0, int faceStyleId = 0, int hairStyleId = 0)
        {
            SkinColorId = skinColorId;
            HairColorId = hairColorId;
            BodyStyleId = bodyStyleId;
            HeadShapeId = headShapeId;
            FaceStyleId = faceStyleId;
            HairStyleId = hairStyleId;
        }

        public bool Equals(CharacterAppearance other) =>
            SkinColorId == other.SkinColorId && HairColorId == other.HairColorId && BodyStyleId == other.BodyStyleId &&
            HeadShapeId == other.HeadShapeId && FaceStyleId == other.FaceStyleId && HairStyleId == other.HairStyleId;
        public override bool Equals(object obj) => obj is CharacterAppearance other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(SkinColorId, HairColorId, BodyStyleId, HeadShapeId, FaceStyleId, HairStyleId);
        public static bool operator ==(CharacterAppearance a, CharacterAppearance b) => a.Equals(b);
        public static bool operator !=(CharacterAppearance a, CharacterAppearance b) => !a.Equals(b);
        public override string ToString() => $"(skin {SkinColorId}, hair {HairColorId}, body {BodyStyleId}, shape {HeadShapeId}, face {FaceStyleId}, hairStyle {HairStyleId})";
    }
}
