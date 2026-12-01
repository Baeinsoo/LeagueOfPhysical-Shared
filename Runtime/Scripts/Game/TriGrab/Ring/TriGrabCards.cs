using System;

namespace LOP.TriGrab
{
    /// <summary>시안(trigrab-ring3d-v32)의 pickRule·randCard·valid·isOk·isTrap·sample. 바탕 속임·잡동사니 그림은 늘 켜짐.</summary>
    public static class TriGrabCards
    {
        public const int Animals = 4;
        public const int Pics = 7;
        const int SampleTries = 1500;
        const double JunkRate = 0.28;

        public static readonly string[] PicNames = { "고양이", "강아지", "돼지", "개구리", "바나나", "양말", "변기" };

        /// <summary>솟아오르는 정도 0~1(시안 popK). 0.5 미만이면 아직 손에 안 닿는다.</summary>
        public static float PopK(TriGrabCard c, long tick)
        {
            float k = Math.Min(1f, (float)(tick - c.BornTick) / TriGrabConfig.PopTicks);
            return 1f - (1f - k) * (1f - k);
        }

        public static TriGrabFace FaceOf(TriGrabCard c)
            => new TriGrabFace { Pic = c.Pic, WordType = c.WordType, Word = c.Word, Ink = c.Ink, Fill = c.Fill };

        public static TriGrabRule PickRule(Random rng, TriGrabRule? previous)
        {
            int k = rng.Next(4);
            if (previous.HasValue && k == (int)previous.Value.Type)
            {
                // 같은 종류가 이어지지 않게 나머지 셋 중 하나.
                k = (k + 1 + rng.Next(3)) % 4;
            }
            var type = (TriGrabRuleType)k;
            int v = rng.Next(TriGrabColors.Count);
            var wt = type == TriGrabRuleType.Word
                ? (rng.NextDouble() < 0.5 ? TriGrabWordType.Color : TriGrabWordType.Animal)
                : type == TriGrabRuleType.Pic ? TriGrabWordType.Animal : TriGrabWordType.Color;
            int lure = rng.Next(TriGrabColors.Count - 1);
            if (lure >= v) lure++;
            int lurePic = rng.Next(Animals - 1);
            if (lurePic >= v) lurePic++;
            return new TriGrabRule(type, v, wt, lure, lurePic);
        }

        static TriGrabFace Raw(TriGrabRule R, Random rng)
        {
            var f = new TriGrabFace
            {
                Pic = rng.NextDouble() < JunkRate ? Animals + rng.Next(Pics - Animals) : rng.Next(Animals),
                WordType = rng.NextDouble() < 0.5 ? TriGrabWordType.Color : TriGrabWordType.Animal,
                Word = rng.Next(4),
                Ink = rng.Next(4),
                Fill = rng.Next(4),
            };
            switch (R.Type)
            {
                case TriGrabRuleType.Ink:
                    if (rng.NextDouble() < .35) { f.WordType = TriGrabWordType.Color; f.Word = R.Value; }
                    if (rng.NextDouble() < .3) f.Ink = R.Value;
                    if (rng.NextDouble() < .3) f.Fill = R.Value;
                    break;
                case TriGrabRuleType.Word:
                    if (rng.NextDouble() < .35) { f.WordType = R.WordType; f.Word = R.Value; }
                    if (R.WordType == TriGrabWordType.Animal && rng.NextDouble() < .35 && f.Pic < Animals) f.Pic = R.Value;
                    if (R.WordType == TriGrabWordType.Color && rng.NextDouble() < .3) f.Ink = R.Value;
                    break;
                case TriGrabRuleType.Pic:
                    if (rng.NextDouble() < .35 && f.Pic < Animals) f.Pic = R.Value;
                    if (rng.NextDouble() < .4) { f.WordType = TriGrabWordType.Animal; f.Word = R.Value; }
                    break;
                default:
                    if (rng.NextDouble() < .35 && f.Pic < Animals) { f.WordType = TriGrabWordType.Animal; f.Word = f.Pic; }
                    if (rng.NextDouble() < .3) { f.WordType = TriGrabWordType.Color; f.Word = f.Ink; }
                    break;
            }
            return f;
        }

        /// <summary>규칙에 어긋나지 않는 카드 중 want를 만족하는 것. 1500번 안에 못 찾으면 null.</summary>
        public static TriGrabFace? Sample(TriGrabRule rule, Random rng, Func<TriGrabFace, bool> want)
        {
            for (int i = 0; i < SampleTries; i++)
            {
                var f = Raw(rule, rng);
                if (Valid(f, rule) && want(f)) return f;
            }
            return null;
        }

        /// <summary>글씨 색과 바탕이 같으면 글씨가 안 보인다. 색 이름을 자기 색으로 쓴 카드는 Match의 함정으로만 쓴다.</summary>
        public static bool Valid(TriGrabFace f, TriGrabRule rule)
        {
            if (f.Fill == f.Ink) return false;
            if (rule.Type != TriGrabRuleType.Match && f.WordType == TriGrabWordType.Color && f.Word == f.Ink) return false;
            return true;
        }

        public static bool IsOk(TriGrabFace f, TriGrabRule R)
        {
            switch (R.Type)
            {
                case TriGrabRuleType.Ink: return f.Ink == R.Value;
                case TriGrabRuleType.Word: return f.WordType == R.WordType && f.Word == R.Value;
                case TriGrabRuleType.Pic: return f.Pic == R.Value;
                default: return f.WordType == TriGrabWordType.Animal && f.Word == f.Pic;
            }
        }

        /// <summary>정답은 아니지만 주문의 낱말·색·그림 중 하나와 닮아 손이 먼저 나가는 카드.</summary>
        public static bool IsTrap(TriGrabFace f, TriGrabRule R)
        {
            bool color = f.WordType == TriGrabWordType.Color, animal = f.WordType == TriGrabWordType.Animal;
            switch (R.Type)
            {
                case TriGrabRuleType.Ink:
                    return (color && f.Word == R.Value) || f.Fill == R.Value || (animal && f.Ink == R.Lure);
                case TriGrabRuleType.Word:
                    return R.WordType == TriGrabWordType.Animal
                        ? f.Pic == R.Value || (color && f.Ink == R.Value)
                        : f.Ink == R.Value || f.Fill == R.Value;
                case TriGrabRuleType.Pic:
                    return animal && f.Word == R.Value;
                default:
                    return (color && f.Word == f.Ink) || (animal && f.Pic < Animals);
            }
        }
    }
}
