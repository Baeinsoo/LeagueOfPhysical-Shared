namespace LOP
{
    /// <summary>캐릭터 외형과 메시지 사이의 변환. 보내는 곳이 둘(생성·결과), 받는 곳이 하나라 칸을 빠뜨리지 않게 한곳에 둔다.</summary>
    public static class CharacterAppearanceWire
    {
        public static CharacterAppearanceInfo ToInfo(CharacterAppearance a) => new CharacterAppearanceInfo
        {
            SkinColorId = a.SkinColorId,
            HairColorId = a.HairColorId,
            BodyStyleId = a.BodyStyleId,
            HeadShapeId = a.HeadShapeId,
            FaceStyleId = a.FaceStyleId,
            HairStyleId = a.HairStyleId,
        };

        /// <summary>칸이 없으면(옛 서버) 전부 0.</summary>
        public static CharacterAppearance FromInfo(CharacterAppearanceInfo info) => info == null
            ? default
            : new CharacterAppearance(info.SkinColorId, info.HairColorId, info.BodyStyleId, info.HeadShapeId, info.FaceStyleId, info.HairStyleId);
    }
}
