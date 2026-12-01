using System.Numerics;

namespace LOP.TriGrab
{
    public enum TriGrabColor { Red = 0, Yellow = 1, Blue = 2, Green = 3 }

    public static class TriGrabColors
    {
        public const int Count = 4;

        /// <summary>글씨용 밝은색(빨강·노랑·파랑·초록 순서).</summary>
        public static readonly string[] InkHex = { "#ff4d4d", "#ffd23f", "#4d8dff", "#3ddc84" };

        /// <summary>바탕용 진한색.</summary>
        public static readonly string[] FillHex = { "#8a2a2a", "#8a7414", "#23468c", "#1b7346" };
    }

    public enum TriGrabRuleType { Ink, Word, Pic, Match }

    /// <summary>글자 칸에 쓰인 것이 색 이름인지 동물 이름인지.</summary>
    public enum TriGrabWordType { Color = 0, Animal = 1 }

    /// <summary>Prep = 주문, Live = 잡기, Resolved = 결과.</summary>
    public enum TriGrabPhase { Waiting, Prep, Live, Resolved, Over }

    /// <summary>
    /// Value는 Match 규칙에선 쓰지 않는다. Lure는 Value와 다른 "미끼" 색, LurePic은 Value와 다른 "미끼" 동물.
    /// WordType은 Word 규칙에서 색 이름을 찾는지 동물 이름을 찾는지(Pic은 늘 동물).
    /// </summary>
    public readonly struct TriGrabRule
    {
        public readonly TriGrabRuleType Type;
        public readonly int Value;
        public readonly TriGrabWordType WordType;
        public readonly int Lure;
        public readonly int LurePic;

        public TriGrabRule(TriGrabRuleType type, int value, TriGrabWordType wordType, int lure, int lurePic)
        {
            Type = type;
            Value = value;
            WordType = wordType;
            Lure = lure;
            LurePic = lurePic;
        }

        /// <summary>색만 쓰던 옛 모양(와이어·클라가 아직 이 모양을 쓴다).</summary>
        public TriGrabRule(TriGrabRuleType type, int value, int lure)
            : this(type, value, TriGrabWordType.Color, lure, 0) { }
    }

    /// <summary>카드 앞면에 보이는 것 전부. 그림(Pic 0~3 동물, 4~6 잡동사니)·글자·글씨 색·바탕.</summary>
    public struct TriGrabFace
    {
        public int Pic;
        public TriGrabWordType WordType;
        public int Word;
        public int Ink;
        public int Fill;
    }

    public sealed class TriGrabCard
    {
        public int Id;
        public int Word;
        public int Ink;
        public int Fill;
        public int Pic;
        public TriGrabWordType WordType;
        public bool Ok;
        public long BornTick;
        public Vector2 Pos;
        public Vector2 Vel;
        public bool Gone;
        /// <summary>끌고 가는 사람. 없으면 null.</summary>
        public string CarriedBy;
        public long BumpTick;
        /// <summary>대형 안의 자리: 어느 구역(자리 번호)·그 자리 기준 앞/옆 거리·돌기 위상.</summary>
        public int Sector;
        public float Lf;
        public float Ll;
        public float Phase;
    }
}
