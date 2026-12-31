using GameFramework;
using UnityEngine;
using VContainer;

namespace LOP
{
    /// <summary>
    /// 맵 씬에 놓는 추격자·수동 대시 스위치. 맵이 올라올 때 <see cref="FlappyMapRulesField"/>를
    /// 주입받아 스스로 값을 넣는다.
    ///
    /// <para><see cref="FlappyBoostPad"/>와 같은 이유로 <b>공용 패키지</b>에 있다: 맵 씬은 클라에서
    /// 만들고 서버가 읽는데, 스크립트가 한쪽에만 있으면 반대쪽에서 missing script가 되고 그 빈
    /// 컴포넌트가 씬 주입을 끊는다.</para>
    ///
    /// <para>이 마커가 없는 맵(지금의 라이브 맵)에서는 필드가 기본값(둘 다 꺼짐)으로 남는다 —
    /// 추격자는 아무도 잡지 않고, 대시는 다이브로 못 차고 부스트 패드로만 받는다.</para>
    /// </summary>
    // 이 표시가 없으면 유니티는 플레이 중이 아닐 때 Awake/OnDestroy 같은 생명주기 함수를
    // 아예 불러 주지 않는다 — 그러면 씬 편집 중에 마커를 지워도 등록 해제가 안 걸린다.
    [ExecuteAlways]
    [SceneInjectMonoBehaviour]
    public class FlappyMapRules : MonoBehaviour
    {
        /// <summary>추격자(뒤에서 오는 벽)가 잡는 판정을 켜나.</summary>
        public bool Chaser;

        /// <summary>다이브로 대시 게이지를 직접 채우나. 꺼져 있으면 부스트 패드로만 대시를 받는다.</summary>
        public bool ManualDash;

        /// <summary>대시 게이지를 빛 알갱이(<see cref="FlappyMoteCluster"/>)로 채우나. 켜면 다이브 충전은 쉰다.</summary>
        public bool MoteCharge;

        /// <summary>알갱이 하나가 채우는 게이지(칸).</summary>
        public float MoteValue = FlappyMapRulesField.DefaultMoteValue;

        /// <summary>몸 표면에서 이만큼 안의 알갱이를 먹는다(m).</summary>
        public float MoteReach = FlappyMapRulesField.DefaultMoteReach;

        /// <summary>날갯짓을 참고 빠르게 떨어지는 동안 대시 게이지가 차나(새 다이브 충전).</summary>
        public bool DiveCharge;

        /// <summary>다이브 충전 문턱 = 최고 낙하 × 이 비율.</summary>
        public float DiveMinFallRatio = FlappyMapRulesField.DefaultDiveMinFallRatio;

        /// <summary>최고 낙하로 떨어질 때 초당 차는 칸.</summary>
        public float DiveRate = FlappyMapRulesField.DefaultDiveRate;

        /// <summary>막 떨어지기 시작했을 때 초당 차는 칸(<see cref="DiveRampSeconds"/>가 0보다 클 때만).</summary>
        public float DiveStartRate;

        /// <summary>깊은 낙하: 날갯짓 없이 이만큼(초) 이어 떨어지는 동안 충전이 <see cref="DiveStartRate"/>에서 <see cref="DiveFullRate"/>까지 빨라진다. 0이면 늘 <see cref="DiveRate"/>.</summary>
        public float DiveRampSeconds;

        /// <summary>깊은 낙하의 가장 빠른 충전(초당 칸). <see cref="DiveRate"/>는 이 칸을 모르는 옛 앱을 위해 예전 값으로 둔다.</summary>
        public float DiveFullRate;

        /// <summary>박아서(스턴) 잃는 게이지(칸). 이미 찬 칸은 지킨다 — 채우던 몫이 이보다 적으면 그만큼만.
        /// 알갱이·다이브로 채우는 맵에서만 쓴다.</summary>
        public float StunLoss = FlappyMapRulesField.DefaultStunLoss;

        /// <summary>
        /// 연속 날갯짓 보상을 이 맵만 따로 정하나(리뷰2 I1). 끄면(기본) 아래 세 칸 값이 무엇이든 <see cref="FlappyFlapComboRules.Default"/>다 —
        /// 번들 빌드는 그때 클래스의 모든 필드를 초기값까지 싣는다. 그래서 "칸이 직렬화 안 됨 = 코드 기본"이 아니다.
        /// 켜야만 아래 칸을 검사해 쓴다(잘못이면 경고하고 기본).
        /// <para>화면 고비(한마디·고리·화음)는 이 칸들과 따로 늘 10·30·50·100, 그 뒤 50마다다 — 간격을 바꿔도 안 따라간다(리뷰2 M2).</para>
        /// </summary>
        public bool ComboOverride;

        /// <summary>보상 간격 — 연속 수가 이 값의 배수가 되는 날갯짓마다 <see cref="ComboDashGains"/>의 k번째 칸을 준다(11-02).
        /// 0이면 이 맵은 보상이 없다. <see cref="ComboOverride"/>가 켜졌을 때만 쓴다.</summary>
        public int ComboStep = FlappyFlapComboRules.DefaultStep;

        /// <summary>간격마다 주는 대시 게이지 표(칸, 0~2, 비지 않고 뒤로 가며 줄지 않게). <see cref="ComboOverride"/>가 켜졌을 때만 쓴다.</summary>
        public float[] ComboDashGains = FlappyFlapComboRules.DefaultGains();

        /// <summary>표가 끝난 뒤 간격마다 주는 칸(표 끝 칸 이상, 2 이하). <see cref="ComboOverride"/>가 켜졌을 때만 쓴다.</summary>
        public float ComboTailGain = FlappyFlapComboRules.DefaultTailGain;

        [Tooltip("출발 자리의 높이가 다를 때, 낮은 자리에 게이지를 조금 채워 주어 공평하게 한다. 다이브로 채우는 맵은 늘 켠다.")]
        public bool EvenStart;

        [Tooltip("첫 문의 아래 끝 높이(m). 위 계산의 기준이다.")]
        public float FirstGateLow;

        private FlappyMapRulesField field;

        [Inject]
        public void Construct(FlappyMapRulesField field)
        {
            this.field = field;
            var flapCombo = FlappyFlapComboRules.Default;
            if (ComboOverride && FlappyFlapComboRules.TryCreate(ComboStep, ComboDashGains, ComboTailGain, out flapCombo) == false)
            {
                Debug.LogWarning("[FlappyMapRules] 연속 날갯짓 보상 값이 잘못돼 기본값을 쓴다 — 간격은 0 이상, 표는 비지 않고 표와 꼬리는 0~2칸이고 뒤로 가며 줄지 않게");
            }
            //  어느 값이 돌았는지 서버 파드 로그에서도 보이게 한 줄 — 덮어쓰기를 안 켠 맵은 기본값이어야 한다.
            Debug.Log($"[FlappyMapRules] 연속 날갯짓 보상 {flapCombo.Describe()}");
            field.Set(Chaser, ManualDash, MoteCharge, MoteValue, MoteReach, DiveCharge, DiveMinFallRatio, DiveRate, StunLoss, flapCombo,
                      DiveStartRate, DiveRampSeconds, DiveFullRate);
            if (EvenStart && TryTopSpawn(out float top))
            {
                field.SetEvenStart(top, FirstGateLow);
            }
        }

        //  꺼 둔 자리 마커도 센다 — 서버 룰이 자리를 고를 때와 같다.
        private bool TryTopSpawn(out float top)
        {
            top = float.MinValue;
            foreach (var spawn in FindObjectsByType<SpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (spawn.gameObject.scene == gameObject.scene)
                {
                    top = Mathf.Max(top, spawn.transform.position.y);
                }
            }
            return top > float.MinValue;
        }

        private void OnDestroy()
        {
            // 라운드가 여러 판이면 맵을 다시 로드한다 — 안 거두면 지난 맵의 룰이 새 맵에 남는다.
            if (field != null)
            {
                field.Clear();
            }
        }
    }
}
