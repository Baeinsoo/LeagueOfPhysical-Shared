using System;
using System.Collections.Generic;

namespace LOP
{
    /// <summary>봇의 솜씨.</summary>
    public readonly struct FlappyBotSkill
    {
        /// <summary>몇 틱 앞까지 내다보나.</summary>
        public readonly int LookTicks;
        /// <summary>장애물에서 이만큼 더 떨어져 난다(m).</summary>
        public readonly float Margin;
        /// <summary>평균 몇 초에 한 번 손이 늦나.</summary>
        public readonly float SlipEverySeconds;
        /// <summary>그때 몇 틱 동안 날갯짓을 놓치나.</summary>
        public readonly int SlipTicks;
        /// <summary>게이지를 채우려고 깊이 떨어지려는 마음(0~1).</summary>
        public readonly float Greed;
        /// <summary>대시할 수 있게 된 뒤 누르기까지 걸리는 시간(초).</summary>
        public readonly float DashDelaySeconds;

        public FlappyBotSkill(int lookTicks, float margin, float slipEverySeconds, int slipTicks, float greed, float dashDelaySeconds)
        {
            LookTicks = lookTicks; Margin = margin; SlipEverySeconds = slipEverySeconds; SlipTicks = slipTicks; Greed = greed; DashDelaySeconds = dashDelaySeconds;
        }

        public static readonly FlappyBotSkill Good = new FlappyBotSkill(110, 0.10f, 14f, 8, 1f, 0.3f);
        public static readonly FlappyBotSkill Normal = new FlappyBotSkill(85, 0.08f, 6f, 11, 0.6f, 1f);
        public static readonly FlappyBotSkill Clumsy = new FlappyBotSkill(65, 0.05f, 4f, 13, 0.2f, 2.5f);

        /// <summary>봇 번호(1부터)에 따라 잘함 · 보통 · 서툶을 돌아가며 준다.</summary>
        public static FlappyBotSkill ForNumber(int n) => (n % 3) switch { 1 => Good, 2 => Normal, _ => Clumsy };
    }

    /// <summary>봇이 지금 아는 자기 몸.</summary>
    public struct FlappyBotBody
    {
        /// <summary>몸 가운데 자리와 세로 속도, 지금 기울기.</summary>
        public float X, Y, Vy, Tilt;
        public float Charge, DashRemaining;
        public bool Stunned;
        /// <summary>앞으로 이만큼(초)은 무적이라 치는 장애물을 지나간다.</summary>
        public float InvulnRemaining;
    }

    /// <summary>
    /// 플래피 봇 한 명의 머리. 사람처럼 날갯짓과 대시 버튼만 누른다.
    /// 앞으로 1~2초 동안 "날갯짓을 할까 말까"를 여러 갈래로 미리 날려 보고, 안 부딪히면서 깊이 떨어지는(게이지가 차는) 길을 고른다.
    /// 완벽하면 재미없으므로 솜씨에 따라 가끔 손이 늦는다.
    /// </summary>
    public sealed class FlappyBotPilot
    {
        private const int StuckTicks = 8, ReplanEvery = 10, MinFlapTicks = 9, MaxNodes = 100;
        private const float GridY = 0.12f, GridVy = 0.7f;

        private struct Node { public float X, Y, Vy, Tilt, Gauge; public int Since, Dive, Parent; public bool Flap; }

        private readonly FlappyConfig config;
        private readonly FlappyMapRulesField rules;
        private readonly FlappyBotSight sight;
        private readonly FlappyPathMoverField wind;
        private readonly FlappyHead head;
        private readonly FlappyBotSkill skill;
        private readonly Random random;
        private readonly float dt;

        private readonly List<List<Node>> layers = new List<List<Node>>();
        private readonly Dictionary<long, int> seen = new Dictionary<long, int>();
        private readonly List<FlightShape> near = new List<FlightShape>();
        private readonly List<Node> thin = new List<Node>();
        private readonly bool[] plan = new bool[FlappyBotSight.Horizon + 1];
        private int planLength, planAt;
        private long lastFlapTick = long.MinValue / 2, slipUntil = long.MinValue, dashReadySince = long.MaxValue, dashEndsAt = long.MinValue;
        private bool slipping;

        public FlappyBotPilot(FlappyConfig config, FlappyMapRulesField rules, FlappyBotSight sight, FlappyPathMoverField wind, FlappyBotSkill skill, int seed, float deltaTime)
        {
            this.config = config;
            this.rules = rules;
            this.sight = sight;
            this.wind = wind;
            this.skill = skill;
            dt = deltaTime;
            head = FlappyBodyShape.HeadFor(config);
            random = new Random(seed);
        }

        /// <summary>출발 전에 출발 틱의 계획을 미리 세운다 — 출발하는 틱에 봇들이 한꺼번에 생각하지 않게.</summary>
        public void Prepare(long startTick, in FlappyBotBody body)
        {
            planLength = Search(startTick, body, skill.LookTicks);
            planAt = 0;
        }

        public void Think(long tick, in FlappyBotBody body, out bool flap, out bool dash)
        {
            flap = dash = false;
            if (body.Stunned) { planLength = 0; return; }
            //  대시 중 날갯짓은 대시를 끊는다. 손을 떼고, 끝나면 대시 전에 봐 둔 길을 이어서 난다.
            if (body.DashRemaining > 0f)
            {
                if (tick >= dashEndsAt) { planLength = 0; }   // 내가 누른 대시가 아니다(부스트 패드)
                return;
            }
            if (tick < dashEndsAt) { planLength = 0; dashEndsAt = long.MinValue; }   // 대시가 일찍 끝났다
            if (random.NextDouble() < dt / skill.SlipEverySeconds) { slipUntil = tick + skill.SlipTicks; }

            bool canDash = body.Charge >= 1f && rules.ManualDash;
            dashReadySince = canDash ? Math.Min(dashReadySince, tick) : long.MaxValue;
            //  대시해도 되나는 가끔만 본다 — 앞을 한 번 더 내다보는 일이라 비싸다.
            if (canDash && (tick - dashReadySince) * dt >= skill.DashDelaySeconds && (tick - dashReadySince) % 5 == 0 && sight.TakeTurn(tick) && DashIsSafe(tick, body))
            {
                dash = true;
                dashReadySince = long.MaxValue;
                return;
            }

            //  손이 늦은 동안은 날갯짓을 놓친다. 어차피 못 누르니 그동안은 생각도 안 한다.
            if (slipping && tick < slipUntil) { return; }
            slipping = false;

            //  계획이 남아 있으면 이번 틱에 이미 다른 봇이 생각했을 때 다음 틱으로 미룬다 — 한 틱에 몰리면 서버가 버벅인다.
            if (planLength == 0 || planAt >= planLength || (planAt >= ReplanEvery && sight.TakeTurn(tick)))
            {
                planLength = Search(tick, body, skill.LookTicks);
                planAt = 0;
                if (planLength < StuckTicks) { planLength = Escape(tick, body); }
            }
            bool wants = planAt < planLength && plan[planAt];
            planAt++;
            if (wants && tick < slipUntil) { slipping = true; planLength = 0; return; }   // 놓쳤으니 계획이 틀어졌다
            if (wants) { lastFlapTick = tick; }
            flap = wants;
        }

        //  대시로 곧게 나간 뒤에도 이어 날 길이 있나. 있으면 그 길이 곧 계획이 되고, 없으면 지금 계획을 건드리지 않는다.
        private bool DashIsSafe(long tick, FlappyBotBody body)
        {
            float remaining = config.DashDuration;
            int used = 0;
            body.Vy = 0f;
            while (remaining > FlappyTickDuration.Epsilon)
            {
                body.X += config.ForwardSpeed * FlappyDashCurve.Multiplier(remaining, config.DashDuration, config.DashMult) * dt;
                body.Tilt = FlappyTilt.Step(body.Tilt, 0f, dt);
                remaining -= dt;
                Gather(tick + used, body.X, body.X, used * dt < body.InvulnRemaining);
                if (Blocked(body.X, body.Y, body.Tilt)) { return false; }
                used++;
            }
            body.InvulnRemaining -= used * dt;
            int left = Math.Min(skill.LookTicks, FlappyBotSight.Horizon - used - 1);
            int length = Search(tick + used, body, left, need: left);
            if (length < left) { return false; }
            planLength = length;
            planAt = 0;
            dashEndsAt = tick + used;
            return true;
        }

        /// <summary>앞을 내다보고 가장 나은 날갯짓 순서를 <see cref="plan"/>에 적는다. 안 부딪히고 갈 수 있는 틱 수를 돌려준다. <paramref name="need"/>틱도 못 가면 적지 않는다.</summary>
        private int Search(long tick, in FlappyBotBody body, int ticks, int need = 1)
        {
            Layer(0).Clear();
            int since = (int)Math.Min(MinFlapTicks, tick - lastFlapTick);
            layers[0].Add(new Node { X = body.X, Y = body.Y, Vy = body.Vy, Tilt = body.Tilt, Since = since, Parent = -1 });
            int reached = 0;
            for (int s = 0; s < ticks; s++)
            {
                List<Node> cur = layers[s], next = Layer(s + 1);
                next.Clear();
                seen.Clear();
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (Node n in cur) { lo = Math.Min(lo, n.X); hi = Math.Max(hi, n.X); }
                Gather(tick + s, lo, hi + config.ForwardSpeed * dt * 2f, s * dt < body.InvulnRemaining);
                for (int i = 0; i < cur.Count; i++)
                {
                    Node from = cur[i];
                    float x = from.X + SpeedAt(from.X, from.Y, tick + s) * dt;
                    for (int a = 0; a < 2; a++)
                    {
                        bool flap = a == 1;
                        if (flap && from.Since < MinFlapTicks) { continue; }
                        float vy = FlappyVerticalKernel.Next(from.Vy, flap, FlappyAirflowKind.None, config.FlapImpulse, config.Gravity, config.MaxFallSpeed, dt, 0f, 0f, 1f);
                        float y = from.Y + vy * dt;
                        float tilt = FlappyTilt.Step(from.Tilt, FlappyTilt.Target(vy, config.FlapImpulse, config.MaxFallSpeed), dt);
                        var to = new Node { X = x, Y = y, Vy = vy, Tilt = tilt, Parent = i, Flap = flap, Since = flap ? 0 : Math.Min(MinFlapTicks, from.Since + 1), Gauge = from.Gauge };
                        if (rules.DiveCharge && FlappyDashSystem.DiveCounts(config, rules, -vy))
                        {
                            to.Dive = from.Dive + 1;
                            to.Gauge += FlappyDashSystem.DiveGain(config, rules, -vy, to.Dive, dt);
                        }
                        long key = ((long)Math.Round(y / GridY) * 4096 + (long)Math.Round(vy / GridVy) + 2048) * 16 + to.Since;
                        bool known = seen.TryGetValue(key, out int at);
                        if (known && next[at].Gauge >= to.Gauge) { continue; }
                        if (Blocked(x, y, tilt)) { continue; }
                        if (known) { next[at] = to; } else { seen[key] = next.Count; next.Add(to); }
                    }
                }
                if (next.Count == 0) { break; }
                if (next.Count > MaxNodes)
                {
                    thin.Clear();
                    for (int i = 0; i < MaxNodes; i++) { thin.Add(next[(int)((long)i * next.Count / MaxNodes)]); }
                    next.Clear();
                    next.AddRange(thin);
                }
                reached = s + 1;
            }
            if (reached < need) { return reached; }

            //  끝까지 간 갈래 가운데: 게이지를 더 채운 길을 좋아하되, 무리 한가운데서 멀수록(가장자리를 스칠수록) 덜 좋아한다.
            List<Node> last = layers[reached];
            float middle = 0f;
            foreach (Node n in last) { middle += n.Y; }
            middle /= last.Count;
            int best = 0;
            float bestScore = float.MinValue;
            for (int i = 0; i < last.Count; i++)
            {
                float score = last[i].Gauge * skill.Greed * 4f - Math.Abs(last[i].Y - middle) * 0.15f;
                if (score > bestScore) { bestScore = score; best = i; }
            }
            for (int s = reached; s > 0; s--) { Node n = layers[s][best]; plan[s - 1] = n.Flap; best = n.Parent; }
            return reached;
        }

        //  기둥에 붙었거나 바로 앞이 막혔다. 코앞에서 뚫린 높이 가운데 가장 가까운 곳으로 오르내린다.
        private int Escape(long tick, in FlappyBotBody body)
        {
            float target = body.Y;
            for (float d = 0f; d <= 10f; d += 0.2f)
            {
                if (Open(body.X, body.Y + d)) { target = body.Y + d; break; }
                if (Open(body.X, body.Y - d)) { target = body.Y - d; break; }
            }
            plan[0] = body.Y + body.Vy * dt * 3f < target && tick - lastFlapTick >= MinFlapTicks;
            return 1;
        }

        //  몸을 이 높이로 옮기면 앞으로 1 m쯤 나아갈 수 있나(안 움직이는 맵만 본다).
        private bool Open(float x, float y)
        {
            for (float ahead = 0.2f; ahead <= 1.2f; ahead += 0.25f)
            {
                if (sight.MapBlocks(x + ahead, y, config.BodyRadius + 0.05f)) { return false; }
                if (head.Exists && sight.MapBlocks(x + ahead - head.Back, y + head.Up, head.Radius + 0.05f)) { return false; }
            }
            return true;
        }

        private List<Node> Layer(int i)
        {
            while (layers.Count <= i) { layers.Add(new List<Node>()); }
            return layers[i];
        }

        private float SpeedAt(float x, float y, long tick)
        {
            if (wind == null || wind.Count == 0 || wind.TryTailWind(x, y, tick, dt, out float strength, out float cap) == false) { return config.ForwardSpeed; }
            return Math.Max(config.ForwardSpeed, Math.Min(config.ForwardSpeed + (FlappyTailWind.Speed - config.ForwardSpeed) * strength, cap));
        }

        //  이번 틱과 다음 틱의 장애물 가운데 가까운 것만 모은다 — 옮긴 자리는 둘 다와 안 겹쳐야 안 맞는다.
        private void Gather(long tick, float lo, float hi, bool ghost)
        {
            float reach = config.BodyRadius + head.Up + head.Radius + 0.3f;
            near.Clear();
            if (ghost) { return; }
            for (int k = 0; k < 2; k++)
            {
                foreach (FlightShape q in sight.ShapesAt(tick + k)) { if (q.MaxX > lo - reach && q.MinX < hi + reach) { near.Add(q); } }
            }
        }

        private bool Blocked(float x, float y, float tilt)
        {
            if (Hits(x, y, config.BodyRadius + skill.Margin)) { return true; }
            if (head.Exists == false) { return false; }
            UnityEngine.Vector3 o = head.Tilted(tilt).Offset;
            return Hits(x + o.x, y + o.y, head.Radius + skill.Margin);
        }

        private bool Hits(float x, float y, float radius)
        {
            for (int i = 0; i < near.Count; i++) { if (near[i].Touches(x, y, radius)) { return true; } }
            return sight.MapBlocks(x, y, radius);
        }
    }
}
