using System.Collections.Generic;

namespace LOP
{
    /// <summary>
    /// 넉백 생존전의 시뮬 코어. 칸 바닥 위를 걷고 탄을 쏘며, 칸이 없는 곳에서는 떨어진다.
    /// 위치·회전·속도는 베이스가 되감기 상태로 담고, 여기서는 몸별 접지·총·피해 쌓임과 날아가는 탄을 더 담는다.
    /// </summary>
    public class KnockbackWorld : GameFramework.World.WorldBase
    {
        private readonly KnockbackMoveSystem moveSystem;
        private readonly GameFramework.World.IMotionBridge motionBridge;
        private readonly KnockbackFireSystem fireSystem;
        private readonly BodyCollisionSystem bodyCollision;
        private readonly KnockbackConfig config;
        private readonly KnockbackPillars pillars;
        private readonly KnockbackPillarColliders pillarColliders;
        private readonly KnockbackOwnHitPrediction ownHit;

        //  서버 KnockbackHitSystem과 같은 기준 — 이보다 낮으면 바닥 밖으로 빠져 떨어지는 중이라 표적이 아니다.
        private const float StandingMinY = -0.05f;

        private sealed class SavedState
        {
            public readonly Dictionary<string, KnockbackSavedBody> Bodies = new Dictionary<string, KnockbackSavedBody>();
            public List<KnockbackShot> Shots;
        }

        private readonly GameFramework.Netcode.SequenceBuffer<SavedState> saved
            = new GameFramework.Netcode.SequenceBuffer<SavedState>(SaveCapacity);

        private readonly List<GameFramework.World.Entity> movers = new List<GameFramework.World.Entity>();
        private readonly List<GameFramework.World.Entity> standing = new List<GameFramework.World.Entity>();

        public KnockbackFloor Floor { get; }

        /// <summary>날아가는 탄들. 탄은 엔티티가 아니라 이 장부에만 있다.</summary>
        public KnockbackShotBook Shots { get; } = new KnockbackShotBook();

        /// <summary>뽑기 캡슐 사실 목록. 이동 시스템과 같은 한 개다 — 몸 막기와 탄 막기가 같은 캡슐을 본다.</summary>
        public KnockbackCapsules Capsules => moveSystem.Capsules;

        public KnockbackWorld(GameFramework.World.EntityRegistry entityRegistry,
                              GameFramework.World.WorldEventBuffer eventBuffer,
                              KnockbackMoveSystem moveSystem,
                              GameFramework.World.IMotionBridge motionBridge,
                              KnockbackFloor floor,
                              KnockbackFireSystem fireSystem,
                              BodyCollisionSystem bodyCollision,
                              KnockbackConfig config,
                              KnockbackPillars pillars = null,
                              KnockbackPillarColliders pillarColliders = null,
                              KnockbackOwnHitPrediction ownHitPrediction = null)
            : base(entityRegistry, eventBuffer)
        {
            ownHit = ownHitPrediction;
            this.moveSystem = moveSystem;
            this.motionBridge = motionBridge;
            this.fireSystem = fireSystem;
            this.bodyCollision = bodyCollision;
            this.config = config;
            this.pillars = pillars;
            this.pillarColliders = pillarColliders;
            Floor = floor;
        }

        /// <summary>서버가 알려 준 남의 탄을 장부에 넣는다. 이미 있으면 false.</summary>
        public bool IngestRemoteShot(in KnockbackShot shot) => IngestRemoteShot(shot, long.MinValue, out _);

        /// <summary>
        /// 서버가 알려 준 남의 탄을 장부에 넣는다. 이미 알던 탄이면 false.
        /// 내 몸 맞음을 예측하는 월드(클라)에서는, 이 탄이 이미 지나간 틱에 내 몸에 닿았어야 했으면
        /// <paramref name="replayFrom"/>에 "이 틱 상태로 되감아 다시 계산하라"를 돌려준다 — 되감기 재생 중
        /// 맞음 판정이 그 틱에 맞음을 넣는다.
        /// <paramref name="confirmedTick"/>은 서버 스냅으로 이미 확정된 마지막 틱이다. 그 틱까지 닿았어야 했으면 그 맞음은
        /// 서버 값이 이미 정했으므로 되감지 않고 이 탄은 예측하지 않는다(낡은 예측 자리로 확정된 과거를 다시 쓰지 않게).
        /// 되감을 상태가 없을 때도 이 탄은 예측하지 않고 서버 결과를 기다린다.
        /// </summary>
        public bool IngestRemoteShot(in KnockbackShot shot, long confirmedTick, out long? replayFrom)
        {
            replayFrom = null;
            var key = shot.Key;
            //  예측으로 이미 맞아 장부에서 빠진 탄이 다시 오면(재전송) 또 넣으면 두 번 맞는다.
            if (removedShots.Contains(key) || predictedHits.ContainsKey(key))
            {
                return false;
            }
            if (Shots.Add(shot) == false)
            {
                return false;
            }

            if (ownHit == null)
            {
                return true;
            }
            switch (FindPastOwnHit(shot, confirmedTick, out long hitTick, out string bodyId))
            {
                case PastHit.Found:
                    long anchor = hitTick - 1;
                    if (saved.TryGet(anchor, out var anchorState) && anchorState.Bodies.ContainsKey(bodyId)
                        && TryGetSavedMotion(anchor, bodyId, out _))
                    {
                        replayFrom = anchor;
                    }
                    else
                    {
                        unpredictedShots.Add(key);
                    }
                    break;
                case PastHit.Unknown:
                    unpredictedShots.Add(key);
                    break;
            }
            return true;
        }

        //  서버가 확정해 지운 탄(맞음). 되감기가 저장본에서 되살리지 못하게 키를 기억해 둔다.
        private readonly HashSet<(string shooterId, long fireTick, int lane)> removedShots = new HashSet<(string, long, int)>();
        //  캡슐에 막혀 장부에서 뺀 탄. 캡슐 깨진 틱이 나중에 앞당겨지면 돌려놓는다(Mutation 참고).
        private readonly List<KnockbackShot> capsuleBlockedShots = new List<KnockbackShot>();

        //  내 몸이 맞았다고 예측해 장부에서 뺀 남의 탄과 그 틱. 되감기 상태다 — 그 틱보다 앞으로 되감으면
        //  탄을 장부로 돌려놓아, 재생이 같은 자리에서 다시 맞힌다(라이브 == 재생).
        private readonly Dictionary<(string shooterId, long fireTick, int lane), (KnockbackShot shot, long hitTick)> predictedHits
            = new Dictionary<(string, long, int), (KnockbackShot, long)>();

        //  내 몸 예측 맞음 중 방패가 막은 것: 막은 몸과 밀렸을 방향. predictedHits에 열쇠가 남아 있는 것만 유효하다(되감기가 같이 지운다).
        private readonly Dictionary<(string shooterId, long fireTick, int lane), (string blockerId, UnityEngine.Vector2 direction)> predictedBlocks
            = new Dictionary<(string, long, int), (string, UnityEngine.Vector2)>();

        /// <summary>내 몸이 남의 탄을 방패로 막았다고 예측한 것(아직 유효한 것). 연출이 서버 확인 전에 "막음!"을 띄울 때 쓴다.</summary>
        public void CollectPredictedShieldBlocks(List<(string blockerId, KnockbackShot shot, UnityEngine.Vector2 direction)> into)
        {
            into.Clear();
            foreach (var pair in predictedBlocks)
            {
                if (predictedHits.TryGetValue(pair.Key, out var hit))
                {
                    into.Add((pair.Value.blockerId, hit.shot, pair.Value.direction));
                }
            }
        }

        //  서버가 "내 몸을 맞혔다"고 확인한 산탄(쏜 사람·쏜 틱). 예측하지 못한 갈래가 맞혔어도 다른 갈래가 또 밀지 않게 한다.
        private readonly HashSet<(string shooterId, long fireTick, int lane)> confirmedVolleyHits = new HashSet<(string, long, int)>();

        //  예측을 판단할 근거(되감을 저장 상태)가 없는 남의 탄. 서버 결과를 기다린다.
        private readonly HashSet<(string shooterId, long fireTick, int lane)> unpredictedShots = new HashSet<(string, long, int)>();

        /// <summary>서버가 확정해 지운 탄을 장부에서 뺀다.</summary>
        /// <param name="hitOwnBody">
        /// 서버가 "이 탄이 내 몸(예측하는 몸)을 맞혔다"고 알렸으면 true. 그때는 예측 기록을 남겨, 맞은 틱보다 앞으로
        /// 되감는 서버 스냅 재생이 같은 맞음을 다시 넣게 한다(서버가 확인한 맞음을 재생이 지우지 않게).
        /// </param>
        public bool RemoveShot(string shooterId, long fireTick, int lane, bool hitOwnBody = false)
        {
            removedShots.Add((shooterId, fireTick, lane));
            if (hitOwnBody)
            {
                confirmedVolleyHits.Add((shooterId, fireTick, lane));
            }
            else
            {
                predictedHits.Remove((shooterId, fireTick, lane));
                predictedBlocks.Remove((shooterId, fireTick, lane));
            }
            return Shots.Remove(shooterId, fireTick, lane);
        }

        /// <summary>
        /// 내 몸에 직접 맞았다고 예측해 장부에서 뺀 폭탄 중, 서버가 아직 확정하지 않은 것(맞은 틱이 maxAgeTicks 안).
        /// 탄 그림이 서버 터짐 사건이 올 때까지 맞은 자리에 붙들어 두는 데 쓴다.
        /// </summary>
        public void CollectPendingPredictedBombs(long tick, long maxAgeTicks, List<(KnockbackShot shot, long hitTick)> into)
        {
            into.Clear();
            foreach (var pair in predictedHits)
            {
                var hit = pair.Value;
                if (hit.shot.IsBomb && removedShots.Contains(pair.Key) == false
                    && hit.hitTick <= tick && tick - hit.hitTick <= maxAgeTicks)
                {
                    into.Add(hit);
                }
            }
        }

        private readonly List<(string targetId, string sourceId)> chainHitsThisTick = new List<(string, string)>();

        /// <summary>이번 틱에 날아가는 몸에 부딪혀 날림이 걸린 (맞은 몸, 부딪혀 온 몸). 막타 크레딧을 서버가 읽는다. 되감기 저장 대상이 아니다.</summary>
        public IReadOnlyList<(string targetId, string sourceId)> ChainHitsThisTick => chainHitsThisTick;

        protected override void Mutation(long tick, float deltaTime)
        {
            chainHitsThisTick.Clear();
            //  기둥 몸을 이 틱 모양으로 세운다 — 이동의 충돌 검사(SyncTransforms 뒤)보다 앞이어야 한다.
            pillarColliders?.Apply(tick);

            if (HasStarted(tick) == false)
            {
                //  출발 전 대기. 속도를 0으로 적어 두는 건 스냅샷과 물리 팔로워가 이 값을 읽기 때문이다.
                foreach (var entity in EntityRegistry.All)
                {
                    var velocity = entity.Get<GameFramework.World.Velocity>();
                    if (velocity != null && entity.Has<GameFramework.World.Simulated>())
                    {
                        velocity.Linear = System.Numerics.Vector3.Zero;
                    }
                }
                return;
            }

            //  발사는 이동 앞이다 — 반동이 이번 틱 속도에 실려야 한다.
            foreach (var entity in EntityRegistry.All)
            {
                if (entity.Has<GameFramework.World.Simulated>() == false)
                {
                    continue;
                }

                fireSystem.Reload(entity, tick);
                entity.Get<OneShotReadiness>()?.RecordFire(tick,
                    KnockbackFireSystem.CanAct(entity, tick) && (entity.Get<KnockbackGun>()?.Ammo ?? 0) >= 1);
                //  서버가 맞았다고 지운 탄은 되감기 재생이 같은 입력으로 다시 쏘아도 장부에 넣지 않는다(탄 수는 쏜 대로 준다).
                firedScratch.Clear();
                if (fireSystem.TryFire(entity, tick, firedScratch) == false)
                {
                    continue;
                }
                long pressedTick = entity.Get<InputBuffer>().Current.FirePressedTick ?? 0;
                foreach (var shot in firedScratch)
                {
                    if (removedShots.Contains(shot.Key) == false && IsReplacedPrediction(shot.Key) == false && Shots.Add(shot))
                    {
                        EventBuffer.Append(new KnockbackShotFiredEvent(shot.ShooterId, shot.FireTick, shot.Origin, shot.Direction, shot.IsBomb, shot.Range, shot.Lane, pressedTick, shot.Glove));
                    }
                }
            }

            motionBridge.SyncTransforms();
            foreach (var entity in EntityRegistry.All)
            {
                if (entity.Has<GameFramework.World.Simulated>() == false)
                {
                    continue;
                }

                motionBridge.Depenetrate(entity);
                motionBridge.Separate(entity);
                moveSystem.Tick(entity, tick, deltaTime);
                motionBridge.PushMotion(entity);
            }

            AddHazardDamage(tick);

            CollectBodies();
            MarkChainHits(tick);
            bodyCollision.Resolve(movers, standing);
            ApplyChainHits(tick);

            //  캡슐에 막혀 뺀 탄을 먼저 돌려놓는다. 클라는 캡슐이 깨진 걸 늦게 알아서, 깨진 틱이 앞당겨지면
            //  막힌 적이 없던 탄이 된다(서버에선 계속 날아갔다). 아래 막기가 아직 막히는 탄만 다시 뺀다.
            foreach (var held in capsuleBlockedShots)
            {
                if (removedShots.Contains(held.Key) == false)
                {
                    Shots.Add(held);
                }
            }
            capsuleBlockedShots.Clear();

            //  앞 틱 선분으로 지운다 — 그 틱의 서버 판정은 이미 끝났으니 순서가 결과를 바꾸지 않는다.
            if (pillars != null)
            {
                Shots.RemoveBlocked(tick - 1, pillars.CollectStanding, pillars.Radius, config, deltaTime);
            }
            if (Capsules.All.Count > 0)
            {
                Shots.RemoveBlocked(tick - 1, Capsules.CollectAliveCenters, Capsules.Radius, config, deltaTime, capsuleBlockedShots);
            }

            Shots.RemoveSpent(tick, config.ShotSpeed, config.ShotRange, deltaTime);
            capsuleBlockedShots.RemoveAll(s => s.IsSpent(tick, config.ShotSpeed, config.ShotRange, deltaTime));
            //  지운 탄의 사거리는 모르니, 가장 긴 사거리로 다 날아갔을 때까지 기억한다.
            removedShots.RemoveWhere(k => LongGone(k, tick, deltaTime));
            droppedPredictions.RemoveWhere(k => LongGone(k, tick, deltaTime));
            if (movedShots.Count > 0)
            {
                ownHitKeys.Clear();
                foreach (var key in movedShots.Keys)
                {
                    if (LongGone(key, tick, deltaTime)) ownHitKeys.Add(key);
                }
                foreach (var key in ownHitKeys) movedShots.Remove(key);
            }
        }

        private bool LongGone((string shooterId, long fireTick, int lane) k, long tick, float deltaTime)
            => new KnockbackShot(k.shooterId, k.fireTick, UnityEngine.Vector2.zero, UnityEngine.Vector2.right)
                .IsSpent(tick, config.ShotSpeed, config.MaxShotRange, deltaTime);

        //  서버가 늦게 받아 쏜 내 탄: 서버가 알려 준 새 탄 → 내가 예측했던 탄. 새 탄은 남의 탄처럼 서버가 한 번만 알려 준
        //  사실이라 되감기가 지우면 안 된다(내 예측 탄은 재생이 다시 쏘지만 이것은 다시 쏘지 않는다).
        private readonly Dictionary<(string shooterId, long fireTick, int lane), (string shooterId, long fireTick, int lane)> movedShots
            = new Dictionary<(string, long, int), (string, long, int)>();
        //  서버가 안 받아 줬거나 다른 틱으로 옮겨 버린 내 예측 탄. removedShots(서버가 맞았다고 확정)와 따로 둔다 —
        //  늦은 발사가 나간 틱에 내가 또 예측으로 쐈으면 두 탄의 열쇠가 같아서, 섞으면 진짜 탄까지 지워진다.
        private readonly HashSet<(string shooterId, long fireTick, int lane)> droppedPredictions = new HashSet<(string, long, int)>();

        private bool IsReplacedPrediction((string shooterId, long fireTick, int lane) key)
            => droppedPredictions.Contains(key) || movedShots.ContainsKey(key);

        /// <summary>서버가 내 발사를 늦게 받아 <paramref name="shot"/>으로 쐈다 — 예측했던 탄을 지우고 이것으로 바꾼다.</summary>
        public void ReplaceOwnShot(in KnockbackShot shot, long pressedTick)
        {
            DropFire(shot.ShooterId, pressedTick);
            if (removedShots.Contains(shot.Key))
            {
                return;   // 맞음 소식이 먼저 왔다
            }
            movedShots[shot.Key] = (shot.ShooterId, pressedTick, shot.Lane);
            ForgetPrediction(shot.Key);   // 같은 틱에 예측으로 쏜 다른 탄이 있을 수 있다
            Shots.Add(shot);
        }

        /// <summary>이 탄이 예측했던 탄에서 옮겨 온 것이면 그 예측 탄의 열쇠. 그림이 자리를 이어 준다.</summary>
        public bool TryGetMovedFrom((string shooterId, long fireTick, int lane) key, out (string shooterId, long fireTick, int lane) predicted)
            => movedShots.TryGetValue(key, out predicted);

        private void DropFire(string shooterId, long pressedTick)
        {
            for (int lane = 0; lane <= 2; lane++)
            {
                var key = (shooterId, pressedTick, lane);
                droppedPredictions.Add(key);
                if (movedShots.ContainsKey(key) == false)
                {
                    ForgetPrediction(key);
                }
            }
        }

        private void ForgetPrediction((string shooterId, long fireTick, int lane) key)
        {
            Shots.Remove(key.shooterId, key.fireTick, key.lane);
            capsuleBlockedShots.RemoveAll(s => s.Key == key);   // 캡슐이 깨지면 여기서 되살아난다
        }

        /// <summary>내가 쏜 것으로 예측했는데 서버가 안 받아 준 발사가 있나.</summary>
        public bool HasRefusedFire(GameFramework.World.Entity shooter, in KnockbackFireAcks acks)
        {
            var gun = shooter?.Get<KnockbackGun>();
            if (gun == null) return false;
            foreach (long t in gun.RecentFires.Keys)
            {
                if (acks.VerdictOf(t) == KnockbackFireVerdict.Refused) return true;
            }
            return false;
        }

        /// <summary>서버가 안 받아 준 내 예측 발사의 탄을 지운다.</summary>
        public void DropRefusedFires(GameFramework.World.Entity shooter, in KnockbackFireAcks acks)
        {
            var gun = shooter?.Get<KnockbackGun>();
            if (gun == null) return;
            foreach (long t in new List<long>(gun.RecentFires.Keys))
            {
                if (acks.VerdictOf(t) != KnockbackFireVerdict.Refused) continue;
                gun.RecentFires.Remove(t);
                DropFire(shooter.Id, t);
            }
        }

        /// <summary>
        /// 서버 값이 담긴 <paramref name="gun"/>에서, 서버가 아직 모르는 내 발사 몫을 뺀다. 이렇게 맞춰 놓아야
        /// "아직 안 알려졌을 뿐인 발사"를 어긋남으로 보고 되감지 않고, 되감더라도 그 발사가 없던 일이 되지 않는다.
        /// </summary>
        public void ChargePendingFires(GameFramework.World.Entity shooter, KnockbackGun gun, KnockbackLoadout loadout, in KnockbackFireAcks acks)
        {
            var mine = shooter?.Get<KnockbackGun>();
            if (mine == null) return;
            foreach (var pair in mine.RecentFires)
            {
                if (acks.VerdictOf(pair.Key) == KnockbackFireVerdict.Pending)
                {
                    fireSystem.Charge(gun, loadout, pair.Key, pair.Value);
                }
            }
        }

        private readonly List<UnityEngine.Vector2> ownHitPillars = new List<UnityEngine.Vector2>();
        private readonly List<(string id, UnityEngine.Vector2 position)> ownHitTarget = new List<(string, UnityEngine.Vector2)>(1);
        private readonly List<(string id, UnityEngine.Vector2 position, int team)> ownHitBlastBody = new List<(string, UnityEngine.Vector2, int)>(1);
        private readonly KnockbackShot[] ownHitShot = new KnockbackShot[1];
        private readonly List<(KnockbackShot shot, string victimId)> ownHitFound = new List<(KnockbackShot, string)>(1);
        private readonly List<(string, long, int)> ownHitKeys = new List<(string, long, int)>();
        private readonly List<KnockbackShot> firedScratch = new List<KnockbackShot>(3);

        //  내 몸이 남의 탄에 맞는 것을 미리 적용한다(클라만 — 서버는 KnockbackHitSystem이 판정한다).
        //  서버가 이동이 다 끝난 뒤(End) 맞음을 넣으므로 같은 자리인 Detection에서, 서버와 같은 식으로 한다.
        //  맞음·위험도·탈락의 최종 결정은 서버 스냅샷이고, 어긋나면 보정이 고친다.
        protected override void Detection(long tick, float deltaTime)
        {
            if (ownHit == null)
            {
                return;
            }

            ForgetOldOwnHits(tick);
            if (HasStarted(tick) == false || Shots.Shots.Count == 0)
            {
                return;
            }

            bool pillarsCollected = false;
            foreach (var entity in EntityRegistry.All)
            {
                var transform = entity.Get<GameFramework.World.Transform>();
                var body = entity.Get<KnockbackBody>();
                var velocity = entity.Get<GameFramework.World.Velocity>();
                if (entity.Has<GameFramework.World.Simulated>() == false || transform == null || body == null || velocity == null
                    || transform.Position.Y < StandingMinY)
                {
                    continue;
                }

                if (pillarsCollected == false)
                {
                    CollectPillars(tick);
                    pillarsCollected = true;
                }

                var position = new UnityEngine.Vector2(transform.Position.X, transform.Position.Z);
                //  장부 순서(발사 틱, 쏜 사람)대로 — 서버도 같은 순서로 적용한다. 맞힌 탄은 빼므로 그때는 칸을 넘기지 않는다.
                var shots = Shots.Shots;
                for (int i = 0; i < shots.Count;)
                {
                    var shot = shots[i];
                    if (HitsOwnBody(shot, entity.Id, position, tick, deltaTime) == false)
                    {
                        i++;
                        continue;
                    }

                    if (TryOwnHitDirection(shot, entity.Id, position, tick, deltaTime, out var direction))
                    {
                        //  방패는 서버와 같은 자리에서 쓴다 — 막으면 밀지 않고, 탄은 맞은 것처럼 지운다.
                        if (KnockbackRules.TryShieldBlock(entity.Get<KnockbackGun>()))
                        {
                            EventBuffer.Append(new KnockbackShieldBlockEvent(entity.Id, shot.ShooterId, shot.FireTick, shot.Lane, direction));
                            predictedBlocks[shot.Key] = (entity.Id, direction);
                        }
                        else
                        {
                            KnockbackRules.ApplyHit(body, velocity, direction, tick, config, deltaTime, shot.Glove);
                        }
                    }
                    Shots.Remove(shot.ShooterId, shot.FireTick, shot.Lane);
                    predictedHits[shot.Key] = (shot, tick);
                }
            }
        }

        private readonly List<(int id, UnityEngine.Vector2 position)> ownHitCapsules = new List<(int, UnityEngine.Vector2)>();

        //  그 틱의 기둥과 캡슐을 모은다 — 둘 다 탄을 막는다.
        private void CollectPillars(long tick)
        {
            Capsules.CollectAlive(tick, ownHitCapsules);
            if (pillars != null)
            {
                pillars.CollectStanding(tick, ownHitPillars);
            }
            else
            {
                ownHitPillars.Clear();
            }
        }

        //  서버 KnockbackHitSystem.FindHits와 같은 판정을 이 몸 하나에 대해: 같은 팀 탄은 지나가고, 기둥이 먼저면 안 맞는다.
        //  남의 몸은 표적에 넣지 않는다 — 남의 몸이 탄을 먼저 막는 일은 서버만 안다(스냅샷 보정이 고친다).
        //  팀전인데 팀을 아직 모르면 판정하지 않는다(아군 탄을 맞음으로 넣지 않게).
        private bool HitsOwnBody(in KnockbackShot shot, string bodyId, UnityEngine.Vector2 position, long tick, float deltaTime)
        {
            if (shot.ShooterId == bodyId || tick < shot.FireTick
                || unpredictedShots.Contains(shot.Key) || VolleyAlreadyHitMe(shot, tick))
            {
                return false;
            }
            int shooterTeam = ownHit.TeamOf(shot.ShooterId);
            int bodyTeam = ownHit.TeamOf(bodyId);
            if (ownHit.TeamMatch && (shooterTeam == 0 || bodyTeam == 0))
            {
                return false;
            }
            if (KnockbackTeams.SameTeam(shooterTeam, bodyTeam))
            {
                return false;
            }

            ownHitTarget.Clear();
            ownHitTarget.Add((bodyId, position));
            ownHitShot[0] = shot;
            KnockbackHits.Find(ownHitShot, ownHitTarget, ownHitPillars, pillars?.Radius ?? 0f, ownHitCapsules, Capsules.Radius,
                               tick, config, deltaTime, ownHitFound);
            return ownHitFound.Count > 0;
        }

        //  보통 탄은 탄 방향, 폭탄은 서버처럼 몸에 닿은 자리에서 터져 그 자리 → 몸 방향으로 민다. 반경 밖이면 서버처럼 밀지 않는다.
        //  폭탄이 기둥·사거리 끝·남의 몸에서 터져 반경으로 미는 것은 예측하지 않는다(서버만 그 순서를 안다).
        private bool TryOwnHitDirection(in KnockbackShot shot, string bodyId, UnityEngine.Vector2 position, long tick, float deltaTime,
                                        out UnityEngine.Vector2 direction)
        {
            if (shot.IsBomb == false)
            {
                direction = shot.Direction;
                return true;
            }

            var center = KnockbackHits.HitPoint(shot, position, tick, config, deltaTime);
            ownHitBlastBody.Clear();
            ownHitBlastBody.Add((bodyId, position, ownHit.TeamOf(bodyId)));
            var pushes = KnockbackBlast.Resolve(center, shot.Direction, config.BlastRadius, ownHitBlastBody, shot.ShooterId, ownHit.TeamOf(shot.ShooterId));
            direction = pushes.Count > 0 ? pushes[0].direction : default;
            return pushes.Count > 0;
        }

        //  되감기가 닿을 수 없을 만큼 오래된 기록은 버린다.
        private void ForgetOldOwnHits(long tick)
        {
            long oldest = tick - SaveCapacity;
            if (predictedHits.Count > 0)
            {
                ownHitKeys.Clear();
                foreach (var pair in predictedHits)
                {
                    if (pair.Value.hitTick < oldest)
                    {
                        ownHitKeys.Add(pair.Key);
                    }
                }
                for (int i = 0; i < ownHitKeys.Count; i++)
                {
                    predictedHits.Remove(ownHitKeys[i]);
                    predictedBlocks.Remove(ownHitKeys[i]);
                }
            }
            if (unpredictedShots.Count > 0)
            {
                ownHitKeys.Clear();
                foreach (var key in unpredictedShots)
                {
                    if (key.fireTick < oldest)
                    {
                        ownHitKeys.Add(key);
                    }
                }
                for (int i = 0; i < ownHitKeys.Count; i++)
                {
                    unpredictedShots.Remove(ownHitKeys[i]);
                }
            }
            if (confirmedVolleyHits.Count > 0)
            {
                confirmedVolleyHits.RemoveWhere(k => k.fireTick < oldest);
            }
        }

        private enum PastHit { None, Found, Unknown }

        //  저장된(지나간) 틱 중 이 탄이 예측하는 내 몸에 처음 닿는 틱을 찾는다. 그 틱에 몸이 있던 자리는 저장본에서 읽는다 —
        //  저장은 이동이 끝난 뒤라 Detection이 본 자리와 같다. 다 쓴 탄·기둥에 막힌 탄은 그 틱에서 멈춘다(월드가 지우는 차례와 같다).
        //  탄은 사거리만큼만 날아가므로 훑는 틱 수는 탄 수명(사거리를 틱당 거리로 나눈 만큼)을 넘지 않는다.
        //  서버가 확정한 틱(confirmedTick) 이하에서 닿으면 그 맞음은 서버가 이미 정했다(맞았으면 서버 값에 들어 있고, 그 앞 저장 자리는
        //  보정 전이라 믿을 수 없다) — 이 탄은 예측하지 않고 서버를 따른다(Unknown). 그 뒤에 닿아야 되감기를 청한다.
        //  예측하는 몸의 저장이 빠진 틱(첫 저장 뒤)을 만나도 판단할 근거가 없으므로 Unknown이다.
        private PastHit FindPastOwnHit(in KnockbackShot shot, long confirmedTick, out long hitTick, out string bodyId)
        {
            hitTick = 0;
            bodyId = null;
            if (LatestSavedTick is not long latest)
            {
                return PastHit.None;
            }

            float dt = KnockbackConfig.TickInterval;
            long start = System.Math.Max(shot.FireTick, GameplayStartTick);
            if (FirstSavedTick is long first)
            {
                start = System.Math.Max(start, first);   // 그 앞은 내가 아직 판에 없던 틱이다
            }
            for (long t = start; t <= latest; t++)
            {
                if (shot.IsSpent(t, config.ShotSpeed, config.ShotRange, dt))
                {
                    return PastHit.None;
                }

                CollectPillars(t);
                foreach (var entity in EntityRegistry.All)
                {
                    if (entity.Has<GameFramework.World.Simulated>() == false || entity.Has<KnockbackBody>() == false)
                    {
                        continue;
                    }
                    if (TryGetSavedMotion(t, entity.Id, out var motion) == false)
                    {
                        return PastHit.Unknown;
                    }
                    if (motion.Position.Y < StandingMinY)
                    {
                        continue;
                    }
                    if (HitsOwnBody(shot, entity.Id, new UnityEngine.Vector2(motion.Position.X, motion.Position.Z), t, dt))
                    {
                        hitTick = t;
                        bodyId = entity.Id;
                        return t <= confirmedTick ? PastHit.Unknown : PastHit.Found;
                    }
                }

                if (BlockedByPillar(shot, t, dt))
                {
                    return PastHit.None;
                }
            }
            return PastHit.None;
        }

        private bool BlockedByPillar(in KnockbackShot shot, long tick, float dt)
        {
            KnockbackHits.Segment(shot, tick, config, dt, out var from, out var to);
            float reach = (pillars?.Radius ?? 0f) + config.ShotRadiusOf(shot);
            foreach (var pillar in ownHitPillars)
            {
                if (KnockbackHitTest.SegmentHitsCircle(from, to, pillar, reach, out _))
                {
                    return true;
                }
            }
            float capsuleReach = Capsules.Radius + config.ShotRadiusOf(shot);
            foreach (var capsule in ownHitCapsules)
            {
                if (KnockbackHitTest.SegmentHitsCircle(from, to, capsule.position, capsuleReach, out _))
                {
                    return true;
                }
            }
            return false;
        }

        //  위험 지대에 서 있는 몸의 위험도를 올린다. 소수 누적 없이 틱 번호로 정해 되감아도 같다.
        private void AddHazardDamage(long tick)
        {
            int interval = config.HazardDamageIntervalTicks;
            if (interval <= 0 || tick % interval != 0)
            {
                return;
            }

            foreach (var entity in EntityRegistry.All)
            {
                var transform = entity.Get<GameFramework.World.Transform>();
                var body = entity.Get<KnockbackBody>();
                var ground = entity.Get<GameFramework.World.GroundState>();
                if (entity.Has<GameFramework.World.Simulated>() == false || transform == null || body == null || ground == null)
                {
                    continue;
                }

                //  떨어지는 중(접지 아님)이거나 이미 떨어져 탈락한 몸은 올리지 않는다.
                if (ground.IsGrounded && Floor.InHazard(transform.Position.X, transform.Position.Z, tick))
                {
                    body.DamagePercent += 1;
                }
            }
        }

        //  날아가는 몸에 맞닿은 몸은 충돌로 속도를 받는 순간 같이 날려진다 — 줄줄이 떨어지는 장면.
        //  누가 날아가는 중이었는지는 속도를 푸는 "앞"의 상태로 정한다(푼 뒤엔 서로 얽힌다).
        private readonly List<GameFramework.World.Entity> chainTargets = new List<GameFramework.World.Entity>();
        private readonly List<System.Numerics.Vector3> chainBefore = new List<System.Numerics.Vector3>();
        private readonly List<string> chainSources = new List<string>();
        private readonly List<bool> chainTargetWasFlying = new List<bool>();

        private static UnityEngine.Vector3 ToUnity(System.Numerics.Vector3 v) => new UnityEngine.Vector3(v.X, v.Y, v.Z);

        private static bool IsFlying(GameFramework.World.Entity entity, long tick)
            => tick < (entity.Get<KnockbackBody>()?.KnockbackEndTick ?? long.MinValue);

        private void MarkChainHits(long tick)
        {
            chainTargets.Clear();
            chainBefore.Clear();
            chainSources.Clear();
            chainTargetWasFlying.Clear();
            foreach (var mover in movers)
            {
                if (mover.Has<KnockbackBody>() == false)
                {
                    continue;
                }

                var moverPos = ToUnity(mover.Get<GameFramework.World.Transform>().Position);
                foreach (var other in standing)
                {
                    if (ReferenceEquals(other, mover) || IsFlying(other, tick) == false)
                    {
                        continue;
                    }

                    var otherPos = ToUnity(other.Get<GameFramework.World.Transform>().Position);
                    if (BodyOverlap.TryCompute(moverPos, otherPos, BodySizes.CharacterRadius, BodySizes.CharacterHeight,
                                               out _, out _))
                    {
                        chainTargets.Add(mover);
                        chainBefore.Add(mover.Get<GameFramework.World.Velocity>().Linear);
                        chainSources.Add(other.Id);
                        chainTargetWasFlying.Add(IsFlying(mover, tick));
                        break;
                    }
                }
            }
        }

        private void ApplyChainHits(long tick)
        {
            for (int i = 0; i < chainTargets.Count; i++)
            {
                var entity = chainTargets[i];
                if (entity.Get<GameFramework.World.Velocity>().Linear == chainBefore[i])
                {
                    continue;
                }

                var body = entity.Get<KnockbackBody>();
                body.KnockbackEndTick = System.Math.Max(body.KnockbackEndTick, KnockbackRules.StunEndTick(body, tick, config));
                //  크레딧은 "걷다가 처음 날려진 몸"만 물려받는다. 이미 날아가던 몸의 크레딧(직접 맞음 등)은 지키려고 목록에서 뺀다.
                if (chainTargetWasFlying[i] == false)
                {
                    chainHitsThisTick.Add((entity.Id, chainSources[i]));
                }
            }
        }

        //  id 순으로 세운다 — 푸는 순서가 클·서에서 같아야 같은 결과가 나온다.
        private void CollectBodies()
        {
            movers.Clear();
            standing.Clear();
            foreach (var entity in EntityRegistry.All)
            {
                var transform = entity.Get<GameFramework.World.Transform>();
                if (entity.Get<EntityKind>()?.Kind != EntityType.Character)
                {
                    continue;
                }

                if (transform == null || entity.Has<GameFramework.World.Velocity>() == false
                    || entity.Has<GameFramework.World.CapsuleShape>() == false)
                {
                    continue;
                }

                //  떨어지는 몸은 더 부딪히지 않는다 — 부딪히는 쪽(movers)도 마찬가지여야 클라가 서버와 같다.
                if (transform.Position.Y < -0.05f)
                {
                    continue;
                }

                standing.Add(entity);
                if (entity.Has<GameFramework.World.Simulated>())
                {
                    movers.Add(entity);
                }
            }
            movers.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            standing.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        }

        protected override void SaveGameState(long tick)
        {
            var state = new SavedState { Shots = Shots.Capture() };
            foreach (var entity in EntityRegistry.All)
            {
                if (entity.Has<GameFramework.World.Simulated>() == false)
                {
                    continue;
                }

                var ground = entity.Get<GameFramework.World.GroundState>();
                var gun = entity.Get<KnockbackGun>();
                var body = entity.Get<KnockbackBody>();
                var loadout = entity.Get<KnockbackLoadout>();
                if (ground == null && gun == null && body == null && loadout == null)
                {
                    continue;
                }

                state.Bodies[entity.Id] = new KnockbackSavedBody
                {
                    IsGrounded = ground != null && ground.IsGrounded,
                    KnockbackEndTick = body != null ? body.KnockbackEndTick : long.MinValue,
                    DamagePercent = body != null ? body.DamagePercent : 0,
                    Ammo = gun != null ? gun.Ammo : 0,
                    NextReloadTick = gun != null ? gun.NextReloadTick : long.MaxValue,
                    CooldownEndTick = gun != null ? gun.CooldownEndTick : 0,
                    Skill = gun != null ? gun.Skill : KnockbackSkill.None,
                    RapidEndTick = gun != null ? gun.RapidEndTick : 0,
                    GloveLevel = loadout != null ? loadout.GloveLevel : 0,
                    SpeedLevel = loadout != null ? loadout.SpeedLevel : 0,
                    RangeLevel = loadout != null ? loadout.RangeLevel : 0,
                    AmmoBonus = loadout != null ? loadout.AmmoBonus : 0,
                    SuperGauge = loadout != null ? loadout.SuperGauge : 0,
                };
            }
            saved.Record(tick, state);
        }

        protected override bool LoadGameState(long tick)
        {
            if (saved.TryGet(tick, out var state) == false)
            {
                return false;
            }

            foreach (var pair in state.Bodies)
            {
                var entity = EntityRegistry.Get(pair.Key);
                if (entity == null)
                {
                    continue;
                }

                var s = pair.Value;
                var ground = entity.Get<GameFramework.World.GroundState>();
                if (ground != null)
                {
                    ground.IsGrounded = s.IsGrounded;
                }
                var gun = entity.Get<KnockbackGun>();
                if (gun != null)
                {
                    gun.Ammo = s.Ammo;
                    gun.NextReloadTick = s.NextReloadTick;
                    gun.CooldownEndTick = s.CooldownEndTick;
                    gun.Skill = s.Skill;
                    gun.RapidEndTick = s.RapidEndTick;
                    //  되감은 틱 뒤의 발사는 재생이 다시 쏘며 다시 적는다.
                    foreach (long t in new List<long>(gun.RecentFires.Keys))
                    {
                        if (t > tick) gun.RecentFires.Remove(t);
                    }
                }
                var body = entity.Get<KnockbackBody>();
                if (body != null)
                {
                    body.KnockbackEndTick = s.KnockbackEndTick;
                    body.DamagePercent = s.DamagePercent;
                }
                var loadout = entity.Get<KnockbackLoadout>();
                if (loadout != null)
                {
                    loadout.SpeedLevel = s.SpeedLevel;
                    loadout.RangeLevel = s.RangeLevel;
                    loadout.AmmoBonus = s.AmmoBonus;
                    loadout.GloveLevel = s.GloveLevel;
                    loadout.SuperGauge = s.SuperGauge;
                }
            }
            //  내 몸이 쏜 탄(예측)만 저장본으로 되돌린다. 남의 탄은 서버가 한 번만 알려 준 사실이라
            //  저장본에 없어도 지우지 않고, 서버가 지운 탄은 저장본에 있어도 되살리지 않는다.
            var rebuilt = new List<KnockbackShot>();
            foreach (var shot in Shots.Shots)
            {
                if (IsSimulatedShooter(shot.ShooterId) == false || movedShots.ContainsKey(shot.Key))
                {
                    rebuilt.Add(shot);
                }
            }
            Shots.Restore(new List<KnockbackShot>());
            foreach (var shot in rebuilt)
            {
                Shots.Add(shot);
            }
            foreach (var shot in state.Shots)
            {
                if (IsSimulatedShooter(shot.ShooterId) && removedShots.Contains(shot.Key) == false && IsReplacedPrediction(shot.Key) == false)
                {
                    Shots.Add(shot);
                }
            }
            //  되감은 틱 뒤에 쏜 내 탄은 재생이 다시 쏜다 — 막힌 탄 목록에 남겨 두면 재생이 안 쏜 탄이 되살아난다.
            capsuleBlockedShots.RemoveAll(s => s.FireTick > tick && IsSimulatedShooter(s.ShooterId) && movedShots.ContainsKey(s.Key) == false);
            //  되감은 틱 뒤에 내 몸을 맞혔다고 예측한 남의 탄은 아직 날아가는 중이었다 — 장부로 돌려놓아 재생이 다시 판정하게 한다.
            if (predictedHits.Count > 0)
            {
                ownHitKeys.Clear();
                foreach (var pair in predictedHits)
                {
                    if (pair.Value.hitTick > tick)
                    {
                        ownHitKeys.Add(pair.Key);
                        Shots.Add(pair.Value.shot);
                    }
                }
                foreach (var key in ownHitKeys)
                {
                    predictedHits.Remove(key);
                    predictedBlocks.Remove(key);
                }
            }
            return true;
        }

        //  같은 산탄(쏜 사람·쏜 틱이 같은 갈래들)은 한 몸을 한 번만 민다. 내 몸에 맞았다고 예측한 기록이 곧 그 기억이다 —
        //  되감기가 맞은 틱보다 앞으로 가면 그 기록이 장부로 돌아가므로(LoadGameState), 따로 저장하지 않아도 라이브 == 재생이다.
        //  예측하지 못한 갈래는 그 기록에 없다: 서버가 맞혔다고 확인했거나, 맞았는지 서버만 아는 갈래가 있으면
        //  같은 산탄의 다른 갈래도 예측하지 않는다(서버 결과를 기다린다).
        private bool VolleyAlreadyHitMe(in KnockbackShot shot, long tick)
        {
            if (OtherLaneIn(confirmedVolleyHits, shot) || OtherLaneIn(unpredictedShots, shot))
            {
                return true;
            }
            foreach (var pair in predictedHits)
            {
                if (pair.Key.fireTick == shot.FireTick && pair.Key.lane != shot.Lane && pair.Value.hitTick <= tick
                    && pair.Key.shooterId == shot.ShooterId)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool OtherLaneIn(HashSet<(string shooterId, long fireTick, int lane)> keys, in KnockbackShot shot)
        {
            foreach (var key in keys)
            {
                if (key.fireTick == shot.FireTick && key.lane != shot.Lane && key.shooterId == shot.ShooterId)
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsSimulatedShooter(string shooterId)
            => EntityRegistry.Get(shooterId)?.Has<GameFramework.World.Simulated>() == true;

        /// <summary>그 틱에 저장된 한 몸의 상태. 서버 보정 처리기가 "그때 내 값이 뭐였나"를 물을 때 쓴다.</summary>
        public bool TryGetSaved(long tick, string entityId, out KnockbackSavedBody savedBody)
        {
            savedBody = default;
            return saved.TryGet(tick, out var state) && state.Bodies.TryGetValue(entityId, out savedBody);
        }
    }

    /// <summary>
    /// 클라 월드가 "내 몸(예측하는 몸)이 남의 탄에 맞는 것"을 미리 적용하게 하는 설정.
    /// 서버 월드에는 주지 않는다 — 서버에선 모든 몸이 시뮬 대상이라 서버 판정과 두 번 맞게 된다.
    /// </summary>
    public sealed class KnockbackOwnHitPrediction
    {
        private readonly System.Func<string, int> teamOf;

        /// <param name="teamOf">몸 id → 팀(0 = 팀 없음·모름). 같은 팀 탄은 지나가게 할 때 쓴다.</param>
        /// <param name="teamMatch">팀전이면 true — 쏜 사람이나 내 몸의 팀을 아직 모르면 예측하지 않는다.</param>
        public KnockbackOwnHitPrediction(System.Func<string, int> teamOf, bool teamMatch = false)
        {
            this.teamOf = teamOf;
            TeamMatch = teamMatch;
        }

        public bool TeamMatch { get; }

        public int TeamOf(string entityId) => teamOf?.Invoke(entityId) ?? 0;
    }

    /// <summary>한 틱에 저장된 몸 하나의 넉백 모드 상태.</summary>
    public struct KnockbackSavedBody
    {
        public bool IsGrounded;
        public long KnockbackEndTick;
        public int DamagePercent;
        public int Ammo;
        public long NextReloadTick;
        public long CooldownEndTick;
        public KnockbackSkill Skill;
        public long RapidEndTick;
        public int GloveLevel;
        public int SpeedLevel;
        public int RangeLevel;
        public int AmmoBonus;
        public int SuperGauge;
    }
}
