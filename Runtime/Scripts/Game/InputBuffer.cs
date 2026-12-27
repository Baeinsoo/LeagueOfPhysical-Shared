using System.Collections.Generic;
using GameFramework.World;

namespace LOP
{
    /// <summary>
    /// 플레이어 엔티티가 가진 입력 커맨드 버퍼(순수 데이터 컴포넌트). 클라·서버 공용.
    /// 클라는 로컬 캡처를, 서버는 네트워크로 도착한 커맨드를 틱 키로 여기 채워 두고,
    /// 이동 시스템이 이번 틱에 확정된 <see cref="Current"/>를 읽어 이동을 계산한다.
    /// 채우기/소비/비우기 로직은 <see cref="InputBufferSystem"/>에 둔다(Anemic).
    /// DOTS command stream / Overwatch input buffer / Quake usercmd 큐 대응.
    /// </summary>
    public class InputBuffer : Component
    {
        /// <summary>틱 → 그 틱의 커맨드. 서버는 지터로 몰려온 여러 틱, 클라는 최근 redundancy 윈도우.</summary>
        public SortedDictionary<long, InputCommand> Commands { get; } = new SortedDictionary<long, InputCommand>();

        /// <summary>이번 틱에 소비하기로 확정된 커맨드. 이동 시스템이 읽는다. null = 이번 틱 입력 없음.</summary>
        public InputCommand Current { get; set; }

        /// <summary>중복 제거 기준 — 이 시퀀스 이하는 이미 처리됨. 초기 -1.</summary>
        public long LastProcessedSequence { get; set; } = -1;

        /// <summary>다음에 기대하는 시퀀스(재접속 seq 시드용).</summary>
        public long ExpectedNextSequence { get; set; }

        /// <summary>마지막으로 실제 소비한 커맨드. 유실로 빈 틱을 메울 때(입력 예측) 쓴다.</summary>
        public InputCommand LastReceived { get; set; }

        /// <summary>연속으로 예측해 메운 틱 수. 진짜 커맨드가 오면 0으로 돌아간다.</summary>
        public int PredictedTicks { get; set; }

        /// <summary>
        /// 이번 틱에 늦게 와서 버린 커맨드(틱 순). 서버만 채운다(<see cref="InputBufferSystem.PruneBefore"/>).
        /// 한 번만 실리는 입력(쏘기 등)을 늦게라도 받아 주는 모드가 같은 틱 안에서 읽는다 — 다음 틱엔 비워진다.
        /// </summary>
        public List<KeyValuePair<long, InputCommand>> LateCommands { get; } = new List<KeyValuePair<long, InputCommand>>();

        /// <summary>서버가 본 커맨드 중 가장 늦은 틱(제때 소비했거나 늦어서 버렸거나). 아직 없으면 -1. 서버만 채운다.</summary>
        public long LastSeenTick { get; set; } = -1;

        /// <summary>
        /// 늦게 온 날갯짓·대시를 몇 틱까지 살릴지(<see cref="LateOneShotSystem"/>). 0 = 끔(기본). 모드가 켠다 — 지금은 플래피만 10.
        /// </summary>
        public int LateOneShotWindow { get; set; }

        /// <summary>false면 살리지 않고 "살렸을 것"으로만 센다(측정 판의 기준선). 기본 true.</summary>
        public bool LateOneShotApply { get; set; } = true;

        /// <summary>날갯짓(<see cref="InputCommand.Jump"/>) 장부. 서버만 채운다.</summary>
        public OneShotLedger Flaps { get; } = new OneShotLedger();

        /// <summary>대시(<see cref="InputCommand.Dash"/>) 장부. 서버만 채운다.</summary>
        public OneShotLedger Dashes { get; } = new OneShotLedger();

        /// <summary>늦게 온 발사(<see cref="InputCommand.Fire"/>)를 몇 틱까지 살릴지. 0 = 끔(기본). 넉백만 켠다 — 위 날갯짓 창과 따로다.</summary>
        public int LateFireWindow { get; set; }

        /// <summary>발사 장부. 서버만 채운다.</summary>
        public OneShotLedger Fires { get; } = new OneShotLedger();

        /// <summary>결론 안 난 발사를 누른 순간의 조준 각도(도). 열쇠 = 누른 틱.</summary>
        public Dictionary<long, float> FireAims { get; } = new Dictionary<long, float>();

        /// <summary>입력 도착 타이밍 통계(Phase 4 서버 피드백). 서버만 채운다 — 클라는 사용 안 함.</summary>
        public GameFramework.Netcode.InputTimingTracker TimingTracker { get; } = new GameFramework.Netcode.InputTimingTracker();
    }
}
