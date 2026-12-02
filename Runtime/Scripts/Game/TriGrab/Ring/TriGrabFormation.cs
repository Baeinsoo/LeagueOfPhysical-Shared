using System;
using System.Collections.Generic;
using System.Numerics;

namespace LOP.TriGrab
{
    /// <summary>
    /// 시안(v32)의 자리별 구역 대형. 판을 자리 수만큼 나누고 모든 구역에 같은 모양으로 카드를 둔다.
    /// 카드는 자기 자리 기준 좌표(lf=앞으로, ll=옆으로)로 살며, 작은 원을 그리고 대형 전체가 가운데를 축으로 천천히 돈다.
    /// 어느 자리에서 봐도 판 모양이 늘 같다. 시안 길이 × FormationScale.
    /// </summary>
    public static class TriGrabFormation
    {
        public struct Slot
        {
            public float Lf, Ll, Phase;
        }

        const float K = TriGrabConfig.FormationScale;
        const int TemplateTries = 3000;
        const float MarchStep = 1.5f * K;

        public static int SlotsPerSector(int n) => n <= 4 ? 3 : 2;

        static double SeatAngle(int seat, int n) => seat * 2.0 * Math.PI / n;

        public static Vector2 SeatPoint(int seat, int n)
        {
            double a = SeatAngle(seat, n);
            return new Vector2((float)(Math.Cos(a) * TriGrabConfig.SeatRadius), (float)(Math.Sin(a) * TriGrabConfig.SeatRadius));
        }

        static (double x, double y) ToWorldD(int seat, int n, double lf, double ll)
        {
            double a = SeatAngle(seat, n), seatR = TriGrabConfig.SeatRadius;
            double sx = Math.Cos(a) * seatR, sy = Math.Sin(a) * seatR, fx = -Math.Cos(a), fy = -Math.Sin(a);
            return (sx + fx * lf - fy * ll, sy + fy * lf + fx * ll);
        }

        public static Vector2 ToWorld(int seat, int n, float lf, float ll)
        {
            var p = ToWorldD(seat, n, lf, ll);
            return new Vector2((float)p.x, (float)p.y);
        }

        /// <summary>카드 한 구역 분량의 자리 배치. 가려짐·겹침 없는 배치를 못 찾으면 null.</summary>
        public static Slot[] Template(int n, int k, Random rng)
        {
            double clear = 2 * TriGrabConfig.CoinRadius + 4 * K, amp = TriGrabConfig.LoopRadius;
            double lfMin = 34 * K, lfSpan = TriGrabConfig.SeatRadius - 52 * K, llMax = 40 * K;
            double wallLimit = TriGrabConfig.CardWallRadius - 4 * K - amp;
            var sl = new Slot[k];
            var pts = new (double x, double y)[n * k];
            for (int t = 0; t < TemplateTries; t++)
            {
                for (int j = 0; j < k; j++)
                {
                    sl[j].Lf = (float)(lfMin + rng.NextDouble() * lfSpan);
                    sl[j].Ll = (float)((rng.NextDouble() * 2 - 1) * llMax);
                }
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < k; j++) pts[i * k + j] = ToWorldD(i, n, sl[j].Lf, sl[j].Ll);

                bool ok = true;
                for (int a = 0; a < pts.Length && ok; a++)
                    if (Math.Sqrt(pts[a].x * pts[a].x + pts[a].y * pts[a].y) >= wallLimit) ok = false;
                // 서로 넉넉히 떨어져야 한다(돌면서 가까워질 몫까지).
                for (int a = 0; a < pts.Length && ok; a++)
                    for (int b = a + 1; b < pts.Length; b++)
                    {
                        double dx = pts[a].x - pts[b].x, dy = pts[a].y - pts[b].y;
                        if (Math.Sqrt(dx * dx + dy * dy) < clear + 2 * amp) { ok = false; break; }
                    }
                if (!ok) continue;
                // 자기 자리에서 봤을 때 앞 카드가 뒤 카드를 가리지 않는다.
                for (int f = 0; f < k && ok; f++)
                    for (int m = 0; m < k; m++)
                    {
                        if (f == m || sl[m].Lf >= sl[f].Lf) continue;
                        double af = Math.Atan2(sl[f].Ll, sl[f].Lf), am = Math.Atan2(sl[m].Ll, sl[m].Lf);
                        double miss = Math.Abs(Math.Sin(af - am)) * Math.Sqrt((double)sl[m].Lf * sl[m].Lf + (double)sl[m].Ll * sl[m].Ll);
                        if (miss < clear + amp) { ok = false; break; }
                    }
                if (!ok) continue;
                // 이웃 구역 카드도 내 자리에서 내 카드로 곧게 쏜 손을 막지 않는다(돌면서 둘 다 원을 그리는 몫까지).
                // 대형이 대칭이라 자리 0만 보면 모든 자리가 같다.
                if (BlockedByOtherSector(pts, k, amp)) continue;

                var result = new Slot[k];
                for (int j = 0; j < k; j++)
                {
                    result[j] = sl[j];
                    result[j].Phase = (float)(rng.NextDouble() * 6);
                }
                return result;
            }
            return null;
        }

        static bool BlockedByOtherSector((double x, double y)[] pts, int k, double amp)
        {
            double sx = TriGrabConfig.SeatRadius, sy = 0, block = TriGrabConfig.CoinRadius + TriGrabConfig.HookSlack + 2 * amp;
            for (int j = 0; j < k; j++)
            {
                double dx = pts[j].x - sx, dy = pts[j].y - sy, len = Math.Sqrt(dx * dx + dy * dy);
                double ux = dx / len, uy = dy / len;
                for (int q = k; q < pts.Length; q++)
                {
                    double qx = pts[q].x - sx, qy = pts[q].y - sy, along = qx * ux + qy * uy;
                    if (along <= 0 || along >= len) continue;
                    if (Math.Abs(qx * uy - qy * ux) < block) return true;
                }
            }
            return false;
        }

        /// <summary>대형이 돈 만큼 반영한 카드 자리. startTick은 대형이 돌기 시작한 틱(주문이 깔린 틱).</summary>
        public static Vector2 Pos(TriGrabCard c, int n, float omega, long startTick, long tick)
            => Pos(c, n, omega, startTick, (double)tick);

        /// <summary>틱 사이(소수 틱)의 자리. 그리기용.</summary>
        public static Vector2 Pos(TriGrabCard c, int n, float omega, long startTick, double tick)
        {
            double t = (tick - startTick) * TriGrabConfig.TickSeconds;
            double ph = c.Phase, w = 1.3 + (ph - Math.Floor(ph)) * 0.6, amp = TriGrabConfig.LoopRadius;
            var q = ToWorldD(c.Sector, n, c.Lf + Math.Cos(t * w + ph) * amp, c.Ll + Math.Sin(t * w + ph) * amp);
            double fa = omega * t, co = Math.Cos(fa), si = Math.Sin(fa);
            return new Vector2((float)(q.x * co - q.y * si), (float)(q.x * si + q.y * co));
        }

        /// <summary>from에서 to까지 곧게 뻗은 손이 처음 닿는 카드. 끌려가거나 사라진 카드는 건너뛴다.</summary>
        public static TriGrabCard FirstHit(IReadOnlyList<TriGrabCard> cards, Vector2 from, Vector2 to)
        {
            float reach = TriGrabConfig.CoinRadius + TriGrabConfig.HookSlack;
            var d = to - from;
            float len = d.Length();
            if (len < 1e-6f) return null;
            var u = d / len;
            for (float l = 0; l <= len + TriGrabConfig.CoinRadius; l += MarchStep)
            {
                var p = from + u * l;
                for (int i = 0; i < cards.Count; i++)
                {
                    var c = cards[i];
                    if (c.Gone || c.CarriedBy != null) continue;
                    if (Vector2.Distance(c.Pos, p) < reach) return c;
                }
            }
            return null;
        }

        /// <summary>
        /// 정답 자리 고르기. 모든 자리에서 곧게 쏘면 처음 닿는 카드가 그 정답이어야 하고(가려진 자리 하나에 10점 벌점),
        /// 자리별 거리 차이가 작으며, 지금까지 쌓인 유불리(adv)가 고르게 되는 칸이 좋다.
        /// 맨 위 셋 중 무작위로 골라 예측을 막는다. 못 고르는 일은 없다(가려진 칸뿐이어도 인덱스를 돌려준다).
        /// </summary>
        public static int PickFairSlot(IReadOnlyList<TriGrabCard> laid, IReadOnlyList<Vector2> robots, float[] adv, Random rng)
        {
            int r = robots.Count;
            var cand = new List<(int idx, double score, double mean, double[] ds)>(laid.Count);
            for (int i = 0; i < laid.Count; i++)
            {
                var c = laid[i];
                int blocked = 0;
                var ds = new double[r];
                double sum = 0, min = double.MaxValue, max = double.MinValue;
                for (int p = 0; p < r; p++)
                {
                    if (FirstHit(laid, robots[p], c.Pos) != c) blocked++;
                    ds[p] = Vector2.Distance(c.Pos, robots[p]);
                    sum += ds[p];
                    if (ds[p] < min) min = ds[p];
                    if (ds[p] > max) max = ds[p];
                }
                double mean = Math.Max(sum / Math.Max(r, 1), 1e-6);
                double worst = 0;
                for (int p = 0; p < r; p++) worst = Math.Max(worst, Math.Abs(adv[p] + (mean - ds[p]) / mean));
                cand.Add((i, blocked * 10 + (max - min) / mean + 0.5 * worst, mean, ds));
            }
            if (cand.Count == 0) return -1;
            cand.Sort((a, b) =>
            {
                int s = a.score.CompareTo(b.score);
                return s != 0 ? s : a.idx.CompareTo(b.idx);
            });
            var best = cand[rng.Next(Math.Min(3, cand.Count))];
            for (int p = 0; p < r; p++) adv[p] += (float)((best.mean - best.ds[p]) / best.mean);
            return best.idx;
        }
    }
}
