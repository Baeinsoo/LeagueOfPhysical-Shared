namespace LOP
{
    /// <summary>
    /// 한 틱 분량의 플레이어 조종 커맨드(순수 데이터, 와이어 독립). Quake usercmd / Source CUserCmd 대응.
    /// 클라·서버 모두 이 커맨드를 <see cref="InputBuffer"/>에 채워 넣고, 이동 시스템이 이번 틱 커맨드를 꺼내 쓴다.
    /// proto(와이어)는 송수신 어댑터에서 이 타입으로 변환된다 — 도메인은 이 순수 데이터만 다룬다.
    /// </summary>
    public class InputCommand
    {
        public long SequenceNumber { get; set; }
        public float Horizontal { get; set; }
        public float Vertical { get; set; }
        public bool Jump { get; set; }
        public int AbilityId { get; set; }

        /// <summary>자세 축. 0이면 대자, 1이면 다이브. 사이는 연속이다.</summary>
        public float Posture { get; set; }

        /// <summary>패러세일을 펴고 있나. 자세 축과 무관한 별개 도구다.</summary>
        public bool Glide { get; set; }

        /// <summary>
        /// 자세 슬라이더를 잡고 있나. 자세 값만으로는 <b>"안 잡음"과 "잡았는데 대자"</b>가
        /// 똑같이 0이라 구분할 수 없어서 따로 싣는다 — 그 구분이 스카이다이빙 진입 조건이다.
        /// </summary>
        public bool Posing { get; set; }

        /// <summary>대시 버튼. 누른 틱에만 참인 이산 액션이다(<see cref="Jump"/>와 같은 짝).</summary>
        public bool Dash { get; set; }

        /// <summary>좌우 조준 각도(도). 카메라가 보는 방향을 그대로 싣는다.</summary>
        public float AimYaw { get; set; }

        /// <summary>위아래 조준 각도(도). 양수면 위를 본다.</summary>
        public float AimPitch { get; set; }

        /// <summary>활을 당기고 있나. 손가락을 대고 있는 동안 계속 참인 연속 값이다.</summary>
        public bool Drawing { get; set; }

        /// <summary>손을 뗀 틱에만 참인 이산 액션이다(<see cref="Jump"/>와 같은 짝).</summary>
        public bool Release { get; set; }

        /// <summary>
        /// 손가락을 대고 있는 동안 보내는 당김 목표(0 또는 1) — 더 이상 끈 거리가 아니다.
        /// 실제 당김 정도와 화살 속도는 이 목표를 향해 시뮬(<see cref="ArcheryAimSystem"/>)이
        /// 정해진 속도로 올려가며 걸린 틱 수(=시간)로 정해진다. 취소 판정(임계치 미달)도 이
        /// 필드가 아니라 시뮬이 갖고 있는 <c>ArcheryAim.DrawRatio</c>를 본다. 서버는 이 값을
        /// 그대로 믿지 않고 0~1로 clamp한다 — 클라가 임의 크기를 실어도 결과는 시간으로만
        /// 정해지게 하기 위함이다.
        /// </summary>
        public float DrawRatio { get; set; }

        /// <summary>
        /// 쏜 사람 화면이 이 입력을 만든 순간 보던 틱. 서버가 "얼마나 되감아 맞았는지 볼지"를 정하는 근거다.
        /// 서버는 이 값을 믿고 상한으로 자른다(<c>MountedArcheryLagCompensation</c>).
        /// </summary>
        public long ViewTick { get; set; }

        /// <summary>쏜 틱에만 참인 이산 액션이다(<see cref="Release"/>와 같은 짝). 방향은 <see cref="AimYaw"/>에 실린다.</summary>
        public bool Fire { get; set; }

        /// <summary>늦게 도착해 이번 틱에 쏘는 발사면 원래 누른 틱(서버의 <see cref="LateOneShotSystem"/>이 채운다). null = 이번 틱에 눌렀다.</summary>
        public long? FirePressedTick { get; set; }

        /// <summary>늦게 도착해 이번 틱에 켜진 날갯짓·대시면 원래 누른 틱(<see cref="LateOneShotSystem"/>이 채운다). null = 이번 틱에 눌렀다.
        /// 둘이 한 틱에 몰려 켜졌을 때 무엇을 나중에 눌렀는지 가르는 데 쓴다.</summary>
        public long? JumpPressedTick { get; set; }
        public long? DashPressedTick { get; set; }

        /// <summary>CardRush: 카드 잡기. 누른 틱에만 참인 이산 액션이다(<see cref="Jump"/>·<see cref="Dash"/>·<see cref="Fire"/>와 같은 짝).</summary>
        public bool Grab { get; set; }

        /// <summary>Knockback: 필살기. 누른 틱에만 참인 이산 액션이다(<see cref="Fire"/>와 같은 짝).</summary>
        public bool Super { get; set; }

        /// <summary>값을 모두 옮긴 새 커맨드. 받은 커맨드를 고치지 않고 이번 틱 것만 바꿀 때 쓴다.</summary>
        public InputCommand Clone() => (InputCommand)MemberwiseClone();

        // 진단 로그가 커맨드를 한 줄로 찍을 때 쓴다. 무엇이 실렸는지는 커맨드 자신이 안다 —
        // 읽는 쪽(넷코드 로그)이 필드를 하나씩 나열하면 그쪽이 게임 내용을 알게 된다.
        public override string ToString()
            => $"h={Horizontal:F2} v={Vertical:F2} jump={Jump} ability={AbilityId} posture={Posture:F2} glide={Glide} posing={Posing} dash={Dash} aim=({AimYaw:F1},{AimPitch:F1}) draw={Drawing}({DrawRatio:F2}) release={Release} fire={Fire} grab={Grab} super={Super} view={ViewTick}";
    }
}
