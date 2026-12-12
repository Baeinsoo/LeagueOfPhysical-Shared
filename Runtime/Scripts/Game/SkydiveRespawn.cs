using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 죽었을 때 되돌리는 절차 하나: 마지막으로 지난 선반을 찾고, 여러 명이 겹치지 않게
    /// 흩뿌리고, 텔레포트 + 속도 초기화 + 스태미나 회복 + 자세 되돌리기까지.
    ///
    /// <para>레이저와 문이 똑같은 부활을 한다 — 따로 두면 한쪽만 고쳐지는 날이 온다. 다만
    /// <b>무적 시간·부활 순번</b>처럼 호출마다 값이 바뀌는 상태는 여기 두지 않는다. 레이저와
    /// 문이 같은 무적 타이머를 공유하면, 문에 끼어 죽은 직후 레이저에 걸려도 "아직 무적"으로
    /// 처리되는 것처럼 서로 다른 위험이 한 타이머로 뒤섞인다. 그래서 무적 시간은 각 시스템이
    /// 자기 것을 따로 들고, 부활 순번(선반별로 몇 번째 부활인지)도 호출자가 들고 있다가
    /// <paramref name="spreadOrder"/>로 건넨다 — 이 함수는 그 값을 읽어 각도를 정하고 하나
    /// 늘려 돌려줄 뿐이다.</para>
    /// </summary>
    public static class SkydiveRespawn
    {
        //  같은 자리에 여러 명이 부활하면 서로 밀어낸다(캐릭터끼리는 단단한 벽이다).
        //  public인 이유: 부활 지점이 문 패널과 겹치는지 재는 굽기 검사가 이 흩뿌림 반경까지
        //  넣어야 한다 — 사본을 두면 한쪽만 바뀐다.
        public const float SpreadRadius = 2f;
        private const int RespawnSpreadCount = 6;

        /// <summary>
        /// 되살아날 자리(흩뿌리기 전). 발판 맵이면 내가 저장한 발판, 저장이 없으면 출발 — 아래에 자동 체크포인트가
        /// 있어도 쓰지 않는다(저장 안 한 대가). 발판 없는 맵은 옛 규칙(지나온 가장 낮은 체크포인트).
        /// </summary>
        public static Vector3 BasePoint(GameFramework.World.Entity diver, float deathY, IReadOnlyList<float> shelfYs, float spawnY,
                                        IReadOnlyDictionary<float, Vector3> respawnPoints, SavePadField pads)
        {
            if (pads != null && pads.Count > 0)
            {
                int padId = diver.Get<SkydiveSave>()?.PadId ?? SkydiveSave.None;
                if (pads.TryGetRespawn(padId, out Vector3 padPoint))
                {
                    return padPoint;
                }
                return respawnPoints.TryGetValue(spawnY, out Vector3 spawn) ? spawn : new Vector3(0f, spawnY, 0f);
            }
            float shelfY = SkydiveCheckpoints.LastPassedShelfY(deathY, shelfYs, spawnY);
            return respawnPoints.TryGetValue(shelfY, out Vector3 point) ? point : new Vector3(0f, shelfY, 0f);
        }

        public static void To(GameFramework.World.Entity diver, float deathY, SkydiveConfig config,
                              IReadOnlyList<float> shelfYs, float spawnY,
                              IReadOnlyDictionary<float, Vector3> respawnPoints,
                              ref int spreadOrder, SavePadField pads = null)
        {
            Vector3 basePoint = BasePoint(diver, deathY, shelfYs, spawnY, respawnPoints, pads);
            ApplyAt(diver, basePoint, config.StaminaMax, ref spreadOrder);
            Debug.Log($"[Respawn] {diver.Id} 부활 — 죽은 고도 {deathY:F0} → {basePoint}");
        }

        /// <summary>
        /// 정해진 자리에 되살린다 — 흩뿌림·속도 0·착지 충격 비움·스태미나 가득·대자. 체크포인트 부활과 별 맵의 "다시 떨어지기"가 같이 쓴다.
        /// </summary>
        public static void ApplyAt(GameFramework.World.Entity diver, Vector3 basePoint, float staminaMax, ref int spreadOrder)
        {

            float angle = spreadOrder % RespawnSpreadCount * (2f * Mathf.PI / RespawnSpreadCount);
            spreadOrder++;
            var spread = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * SpreadRadius;

            GameFramework.World.EntityMotionExtensions.Teleport(diver, basePoint + spread);
            GameFramework.World.EntityMotionExtensions.SetVelocity(diver, Vector3.zero);

            //  이 틱 안에 레이저·문·착지 중 다른 사고가 먼저 이 다이버를 이미 부활시켰을 수
            //  있다(한 틱에 두 사고가 겹치는 드문 경우). 그때 착지 충격값을 그대로 두면, 아직
            //  안 돈 SkydiveLandingSystem이 이미 되돌려진 자리를 "죽은 자리"로 알고 한 사고에
            //  선반을 두 번 되돌린다. 여기서 지워 두면 어느 시스템이 먼저 부활시키든 이후
            //  시스템·다음 틱 판정이 낡은 충격값을 보지 않는다.
            var impact = diver.Get<LandingImpact>();
            if (impact != null)
            {
                impact.DownwardSpeed = 0f;
            }

            //  순간이동한 자리는 공중이다 — 서 있던 값이 남으면 다음 틱 판 실어 나르기가 새 자리 발밑을 "서 있던 판"으로 오해한다.
            var ground = diver.Get<GameFramework.World.GroundState>();
            if (ground != null)
            {
                ground.IsGrounded = false;
            }

            var stamina = diver.Get<Stamina>();
            if (stamina != null)
            {
                stamina.Current = staminaMax;
                stamina.EmergencyUsed = false;
                stamina.Exhausted = false;
                stamina.EmergencyRemaining = 0f;
            }

            //  펴진 채로 부활하면 조작이 끊긴 것처럼 보인다. 대자(Axis 0)로 되돌린다.
            var posture = diver.Get<Posture>();
            if (posture != null)
            {
                posture.Gliding = false;
                posture.Axis = 0f;
            }

        }
    }
}
