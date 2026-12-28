using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 뽑기 캡슐 목록. 캡슐마다 (번호, 자리, 생긴 틱, 깨진 틱)만 들고, "그 틱에 있었나"를 계산으로 답한다
    /// (생긴 틱 ≤ 틱 &lt; 깨진 틱). 하늘에서 떨어지는 캡슐은 착지 틱이 생긴 틱이고, 그 전에 미리 목록에 들어온다. 바닥 칸의 무너지는 틱처럼 서버 사실이라 되감기 저장 대상이 아니고,
    /// 되감아 다시 계산해도 그 틱의 모양 그대로다. 번호 순으로 들고 있어 클·서가 같은 순서로 본다.
    /// </summary>
    public sealed class KnockbackCapsules
    {
        /// <summary>아직 안 깨진 캡슐의 깨진 틱.</summary>
        public const long Unbroken = long.MaxValue;

        /// <summary>착지 뒤 이 틱 동안(0.3초) 겹친 몸을 한 번에 빼지 않고 조금씩 민다.</summary>
        public const int LandingTicks = 15;

        public readonly struct Capsule
        {
            public readonly int Id;
            public readonly Vector2 Position;
            public readonly long SpawnTick;
            public readonly long BrokenTick;
            /// <summary>아무도 안 깨면 이 틱부터 없다. 서버가 처음부터 알려 줘 모두가 같은 틱에 치운다.</summary>
            public readonly long ExpireTick;

            public Capsule(int id, Vector2 position, long spawnTick, long brokenTick, long expireTick = Unbroken)
            {
                ExpireTick = expireTick;
                Id = id;
                Position = position;
                SpawnTick = spawnTick;
                BrokenTick = brokenTick;
            }

            /// <summary>막 착지해 밑에 있던 몸을 밀어내는 중인가.</summary>
            public bool IsLandingAt(long tick) => IsAliveAt(tick) && tick < SpawnTick + LandingTicks;

            public bool IsAliveAt(long tick) => SpawnTick <= tick && tick < BrokenTick && tick < ExpireTick;
        }

        private readonly List<Capsule> capsules = new List<Capsule>();

        public float Radius { get; }

        public IReadOnlyList<Capsule> All => capsules;

        public KnockbackCapsules(float radius)
        {
            Radius = radius;
        }

        /// <summary>새 캡슐을 넣는다. 같은 번호가 이미 있으면 false.</summary>
        public bool Add(int id, Vector2 pos, long spawnTick, long expireTick = Unbroken) => Insert(new Capsule(id, pos, spawnTick, Unbroken, expireTick));

        /// <summary>캡슐이 그 틱부터 없다는 사실을 넣는다. 없는 번호면 false.</summary>
        public bool SetBroken(int id, long brokenTick)
        {
            int i = IndexOf(id);
            if (i < 0)
            {
                return false;
            }
            var c = capsules[i];
            capsules[i] = new Capsule(c.Id, c.Position, c.SpawnTick, brokenTick, c.ExpireTick);
            return true;
        }

        /// <summary>서버가 알린 목록으로 통째로 바꾼다. 깨진 틱이 음수면(와이어의 -1) 안 깨진 것으로 본다.</summary>
        public void Replace(IEnumerable<(int id, Vector2 pos, long spawnTick, long brokenTick)> all)
        {
            capsules.Clear();
            foreach (var (id, pos, spawnTick, brokenTick) in all)
            {
                Insert(new Capsule(id, pos, spawnTick, brokenTick < 0 ? Unbroken : brokenTick));
            }
        }

        public void Replace(IEnumerable<Capsule> all)
        {
            capsules.Clear();
            foreach (var capsule in all)
            {
                Insert(capsule);
            }
        }

        public void Clear() => capsules.Clear();

        public bool IsAlive(int id, long tick)
        {
            int i = IndexOf(id);
            return i >= 0 && capsules[i].IsAliveAt(tick);
        }

        public bool TryGet(int id, out Capsule capsule)
        {
            int i = IndexOf(id);
            capsule = i >= 0 ? capsules[i] : default;
            return i >= 0;
        }

        /// <summary>그 틱에 살아 있는 캡슐을 번호 순으로 담는다(목록은 먼저 비운다).</summary>
        public void CollectAlive(long tick, List<(int id, Vector2 pos)> into)
        {
            into.Clear();
            for (int i = 0; i < capsules.Count; i++)
            {
                if (capsules[i].IsAliveAt(tick))
                {
                    into.Add((capsules[i].Id, capsules[i].Position));
                }
            }
        }

        /// <summary>자리만 담는다. 탄 장부의 기둥 막기(<see cref="KnockbackShotBook.RemoveBlocked"/>)에 그대로 넘긴다.</summary>
        public void CollectAliveCenters(long tick, List<Vector2> into)
        {
            into.Clear();
            for (int i = 0; i < capsules.Count; i++)
            {
                if (capsules[i].IsAliveAt(tick))
                {
                    into.Add(capsules[i].Position);
                }
            }
        }

        private int IndexOf(int id)
        {
            for (int i = 0; i < capsules.Count; i++)
            {
                if (capsules[i].Id == id)
                {
                    return i;
                }
            }
            return -1;
        }

        private bool Insert(in Capsule capsule)
        {
            int at = capsules.Count;
            for (int i = 0; i < capsules.Count; i++)
            {
                if (capsules[i].Id == capsule.Id)
                {
                    return false;
                }
                if (at == capsules.Count && capsule.Id < capsules[i].Id)
                {
                    at = i;
                }
            }
            capsules.Insert(at, capsule);
            return true;
        }
    }
}
