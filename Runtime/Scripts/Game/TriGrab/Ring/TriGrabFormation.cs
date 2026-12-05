using System;
using System.Collections.Generic;
using System.Numerics;

namespace LOP.TriGrab
{
    /// <summary>
    /// 시안(V33b)의 자리별 구역 대형. 트랙 길을 자리 수만큼 같은 호 길이로 나누고 모든 구역에 같은 모양으로 카드를 둔다.
    /// 카드는 자기 자리 기준 좌표(lf = 길 가운데에서 안쪽으로, ll = 길을 따라 옆으로)로 살며, 작은 원을 그리고
    /// 대형 전체가 트랙을 따라 천천히 미끄러진다. 시안 길이 × FormationScale.
    /// </summary>
    public static class TriGrabFormation
    {
        public struct Slot
        {
            public float Lf, Ll, Phase;
        }

        const float K = TriGrabConfig.FormationScale;
        // 칸 하나를 다시 처음부터 놓는 횟수 / 칸 하나에 후보를 뽑는 횟수(시안과 같다).
        const int TemplateRestarts = 60;
        const int CandidateTries = 300;
        const float MarchStep = 1.5f * K;
        // 미끄러짐 겹침을 볼 때 한 바퀴를 나누는 수.
        // 한 주문 동안(주문 띄우기 + 잡기 상한 + 결과) 대형이 미끄러질 수 있는 가장 먼 거리와, 그 사이를 재는 간격.
        public static readonly double RoundSlideReach = TriGrabConfig.MaxSlideSpeed * (TriGrabConfig.AskTicks + TriGrabConfig.LiveLimitTicks + TriGrabConfig.ResolvedTicks) * TriGrabConfig.TickSeconds;
        const double SlideCheckStep = 0.5;

        // 7인 이상은 칸 2 배치가 거의 안 나오고(8인 측정 82% 실패) 찾는 데 주문 시작이 100 ms 넘게 걸려 처음부터 칸 1.
        public static int SlotsPerSector(int n) => n <= 4 ? 3 : n <= 6 ? 2 : 1;

        // 자리는 길을 n등분한 칸의 가운데(반 칸 밀림). 4인이면 네 자리가 모두 곧은 쪽과 둥근 끝 사이 모서리에 놓여
        // 트랙의 좌우·상하 대칭으로 서로 같은 자리가 된다 — 곧은 쪽 가운데 자리만 필드에 가까워 유리해지는 일이 없다.
        static double SeatS(int seat, int n) => (seat + 0.5) * TriGrabTrack.Perimeter / n;

        public static Vector2 SeatPoint(int seat, int n) => TriGrabTrack.Point(SeatS(seat, n), TriGrabTrack.Seat);

        static (double x, double y) ToWorldD(int seat, int n, double lf, double ll)
        {
            TriGrabTrack.PointD(SeatS(seat, n) + ll, TriGrabTrack.Seat - lf, out double x, out double y);
            return (x, y);
        }

        public static Vector2 ToWorld(int seat, int n, float lf, float ll)
        {
            var p = ToWorldD(seat, n, lf, ll);
            return new Vector2((float)p.x, (float)p.y);
        }

        /// <summary>
        /// 카드 한 구역 분량의 자리 배치. 칸을 하나씩 놓는다 — 앞서 놓은 칸의 모든 자리 복사본과 겹치지 않는 후보만 받는다.
        /// 필드 안, 서로 넉넉한 거리, 자기 자리에서 앞 카드가 뒤 카드를 안 가림, 모든 자리에서 자기 카드로 곧게 쏜 손을 다른 카드가 안 막음.
        /// 못 찾으면 null.
        /// </summary>
        public static Slot[] Template(int n, int k, Random rng)
        {
            double clear = 2 * TriGrabConfig.CoinRadius + 4 * K, amp = TriGrabConfig.LoopRadius;
            double wallLimit = TriGrabConfig.CardWallRadius - 4 * K - amp;
            double gap = clear + 2 * amp;
            double slideGap = 2 * TriGrabConfig.CoinRadius + 2 * amp;
            var shifted = new (double x, double y)[k * n];
            var seats = new (double x, double y)[n];
            for (int i = 0; i < n; i++)
            {
                var sp = SeatPoint(i, n);
                seats[i] = (sp.X, sp.Y);
            }
            var sl = new Slot[k];
            // pts[j * n + i] = 칸 j의 자리 i 복사본.
            var pts = new (double x, double y)[k * n];
            for (int t = 0; t < TemplateRestarts; t++)
            {
                int placed = 0;
                for (; placed < k; placed++)
                {
                    bool put = false;
                    for (int a = 0; a < CandidateTries && !put; a++)
                    {
                        var q = Candidate(rng, n, wallLimit);
                        int b0 = placed * n;
                        bool ok = true;
                        for (int i = 0; i < n && ok; i++)
                        {
                            var w = ToWorldD(i, n, q.Lf, q.Ll);
                            if (TriGrabTrack.SpineDistance(w.x, w.y) >= wallLimit) ok = false;
                            pts[b0 + i] = w;
                        }
                        // 같은 칸의 다른 자리 복사본, 먼저 놓은 칸의 모든 복사본과 넉넉히 떨어짐.
                        for (int i = 0; i < n && ok; i++)
                            for (int o = 0; o < b0 + i; o++)
                                if (Dist(pts[b0 + i], pts[o]) < gap) { ok = false; break; }
                        if (!ok) continue;
                        // 자기 자리에서 봤을 때 앞 카드가 뒤 카드를 가리지 않는다(자리 기준 좌표로 본다).
                        for (int j = 0; j < placed && ok; j++)
                            if (Hides(q, sl[j], clear + amp) || Hides(sl[j], q, clear + amp)) ok = false;
                        if (!ok) continue;
                        // 모든 자리에서 자기 카드로 곧게 쏜 손을 다른 카드가 막지 않는다.
                        if (AnyHandBlocked(seats, pts, n, placed + 1, amp)) continue;
                        // 한 주문 동안 대형이 어느 쪽으로 미끄러져도 동전끼리 안 겹친다(둥근 끝에선 안쪽 카드 간격이 줄어든다).
                        // 가장 비싼 검사라 맨 뒤에 둔다.
                        if (CrowdsWhileSliding(q, sl, placed, n, slideGap, shifted)) continue;
                        sl[placed] = q;
                        put = true;
                    }
                    if (!put) break;
                }
                if (placed < k) continue;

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

        // 후보 칸: 필드(카드 벽 안)에서 넓이로 고르게 뽑은 점을 자리 0 기준 좌표로 바꾼다.
        // 앞·옆 거리를 고르게 뽑으면 둥근 끝(길 둘레가 길다)과 가장자리 쪽에 몰려 잔디 가운데가 빈다(12-03 사람 판).
        // 옆 거리는 한 구역 폭(둘레/n) 안으로 접는다 — 모든 구역이 같은 모양이라 어느 구역의 점으로 봐도 같은 배치다.
        static Slot Candidate(Random rng, int n, double wallLimit)
        {
            double h = TriGrabTrack.HalfLength, sector = TriGrabTrack.Perimeter / n;
            for (int i = 0; ; i++)
            {
                double x = (rng.NextDouble() * 2 - 1) * (h + wallLimit), y = (rng.NextDouble() * 2 - 1) * wallLimit;
                double d = TriGrabTrack.SpineDistance(x, y);
                if (d >= wallLimit && i < 64) continue;
                double ll = TriGrabTrack.WrapDelta(TriGrabTrack.PathS(x, y) - SeatS(0, n));
                ll -= sector * Math.Round(ll / sector);
                return new Slot { Lf = (float)(TriGrabTrack.Seat - Math.Min(d, wallLimit)), Ll = (float)ll };
            }
        }

        static bool CrowdsWhileSliding(Slot q, Slot[] sl, int placed, int n, double minGap, (double x, double y)[] buf)
        {
            int steps = (int)Math.Ceiling(RoundSlideReach / SlideCheckStep);
            for (int m = -steps; m <= steps; m++)
            {
                if (m == 0) continue;
                double shift = m * RoundSlideReach / steps;
                int count = 0;
                for (int j = 0; j < placed; j++)
                    for (int i = 0; i < n; i++) buf[count++] = ToWorldD(i, n, sl[j].Lf, sl[j].Ll + shift);
                int b0 = count;
                for (int i = 0; i < n; i++) buf[count++] = ToWorldD(i, n, q.Lf, q.Ll + shift);
                for (int a = b0; a < count; a++)
                    for (int b = 0; b < a; b++)
                        if (Dist(buf[a], buf[b]) < minGap) return true;
            }
            return false;
        }

        static double Dist((double x, double y) a, (double x, double y) b)
        {
            double dx = a.x - b.x, dy = a.y - b.y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        // f보다 가까운(lf가 작은) m이 자리에서 f로 가는 줄을 가리는지.
        static bool Hides(Slot f, Slot m, double clear)
        {
            if (m.Lf >= f.Lf) return false;
            double af = Math.Atan2(f.Ll, f.Lf), am = Math.Atan2(m.Ll, m.Lf);
            return Math.Abs(Math.Sin(af - am)) * Math.Sqrt((double)m.Lf * m.Lf + (double)m.Ll * m.Ll) < clear;
        }

        // 놓인 칸(slots개)의 모든 복사본 중, 자리 i에서 자기 구역 카드로 가는 직선에 다른 카드가 걸리는지(둘 다 작은 원을 그리는 몫까지).
        static bool AnyHandBlocked((double x, double y)[] seats, (double x, double y)[] pts, int n, int slots, double amp)
        {
            double block = TriGrabConfig.CoinRadius + TriGrabConfig.HookSlack + 2 * amp;
            int count = slots * n;
            for (int i = 0; i < n; i++)
            {
                var s = seats[i];
                for (int j = 0; j < slots; j++)
                {
                    var c = pts[j * n + i];
                    double dx = c.x - s.x, dy = c.y - s.y, len = Math.Sqrt(dx * dx + dy * dy);
                    if (len < 1e-9) continue;
                    double ux = dx / len, uy = dy / len;
                    for (int q = 0; q < count; q++)
                    {
                        if (q == j * n + i) continue;
                        double qx = pts[q].x - s.x, qy = pts[q].y - s.y, along = qx * ux + qy * uy;
                        if (along <= 0 || along >= len) continue;
                        if (Math.Abs(qx * uy - qy * ux) < block) return true;
                    }
                }
            }
            return false;
        }

        /// <summary>대형이 미끄러진 만큼 반영한 카드 자리. slide는 미끄러짐 속도(m/s, 부호가 방향), startTick은 주문이 깔린 틱.</summary>
        public static Vector2 Pos(TriGrabCard c, int n, float slide, long startTick, long tick)
            => Pos(c, n, slide, startTick, (double)tick);

        /// <summary>틱 사이(소수 틱)의 자리. 그리기용.</summary>
        public static Vector2 Pos(TriGrabCard c, int n, float slide, long startTick, double tick)
        {
            double t = (tick - startTick) * TriGrabConfig.TickSeconds;
            double ph = c.Phase, w = 1.3 + (ph - Math.Floor(ph)) * 0.6, amp = TriGrabConfig.LoopRadius;
            var q = ToWorldD(c.Sector, n, c.Lf + Math.Cos(t * w + ph) * amp, c.Ll + slide * t + Math.Sin(t * w + ph) * amp);
            return new Vector2((float)q.x, (float)q.y);
        }

        /// <summary>
        /// 카드가 잔디 가운데까지 고르게 퍼진 정도(0~1). 가운데 선에서 카드 벽 절반 안에 든 몫과 곧은 쪽 가운데(가로 4칸 중 가운데 두 칸)에
        /// 든 몫의 평균 — 자리에서 가까운 가장자리 카드가 배치 검사를 잘 통과해 그냥 두면 가운데가 빈다(12-03 사람 판).
        /// </summary>
        public static double Coverage(IReadOnlyList<TriGrabCard> cards)
        {
            if (cards.Count == 0) return 0;
            double inner = TriGrabTrack.CardWall * 0.5, mid = (TriGrabTrack.HalfLength + TriGrabTrack.Field) * 0.5;
            int hit = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                var p = cards[i].Pos;
                if (TriGrabTrack.SpineDistance(p) < inner) hit++;
                if (Math.Abs(p.X) < mid) hit++;
            }
            return hit / (2.0 * cards.Count);
        }

        /// <summary>
        /// 모든 자리에서 c로 곧게 쏜 손이 c에 먼저 닿는지 어림으로 본다(<see cref="FirstHit"/>보다 훨씬 싸다).
        /// 걸러 내기용 — 통과한 배치는 FirstHit으로 다시 확인한다.
        /// </summary>
        public static bool RoughlyClearForAll(IReadOnlyList<TriGrabCard> cards, TriGrabCard c, IReadOnlyList<Vector2> from)
        {
            double reach = TriGrabConfig.CoinRadius + TriGrabConfig.HookSlack;
            for (int p = 0; p < from.Count; p++)
            {
                double fx = from[p].X, fy = from[p].Y, dx = c.Pos.X - fx, dy = c.Pos.Y - fy, len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 1e-6) return false;
                double ux = dx / len, uy = dy / len, hitC = len - reach;
                for (int i = 0; i < cards.Count; i++)
                {
                    var q = cards[i];
                    if (q == c || q.Gone || q.CarriedBy != null) continue;
                    double qx = q.Pos.X - fx, qy = q.Pos.Y - fy, along = qx * ux + qy * uy, perp = Math.Abs(qx * uy - qy * ux);
                    if (perp >= reach) continue;
                    double hitQ = along - Math.Sqrt(reach * reach - perp * perp);
                    if (hitQ < hitC + MarchStep && along + reach > 0) return false;
                }
            }
            return true;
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
            var cand = new List<(int idx, double score, double mean, double[] ds, int blocked)>(laid.Count);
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
                cand.Add((i, blocked * 10 + (max - min) / mean + 0.5 * worst, mean, ds, blocked));
            }
            if (cand.Count == 0) return -1;
            cand.Sort((a, b) =>
            {
                int s = a.score.CompareTo(b.score);
                return s != 0 ? s : a.idx.CompareTo(b.idx);
            });
            // 맨 위와 가려진 자리 수가 같은 칸 중에서만 고른다 — 안 가려진 칸이 있으면 가려진 칸은 뽑히지 않는다.
            int pool = 1;
            while (pool < Math.Min(3, cand.Count) && cand[pool].blocked == cand[0].blocked) pool++;
            var best = cand[rng.Next(pool)];
            for (int p = 0; p < r; p++) adv[p] += (float)((best.mean - best.ds[p]) / best.mean);
            return best.idx;
        }
    }
}
