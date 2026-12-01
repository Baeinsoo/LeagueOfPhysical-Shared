using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 태풍에 휩쓸리는 큰 물체의 움직임 처방. 틱만 넣으면 자세가 나온다 — 시뮬(정수 틱)·그림(소수 틱)·되감기가 같은 식을 쓴다.
    /// 맵 원점을 중심으로 돌고, 숨 쉬듯 바깥으로 벌어졌다 돌아온다.
    /// </summary>
    [System.Serializable]
    public struct StormBodyMotion
    {
        public float OrbitRadius, OpenRadius, StartDegrees, DegreesPerTick, SwayDegrees;
        public int SwayPeriod;
        public float OrbitWobble;
        public int OrbitWobblePeriod;
        public float Y, Bob;
        public int BobPeriod;
        public float OpenLift;
        public float YawStartDegrees, YawDegreesPerTick, YawSwayDegrees;
        public int YawSwayPeriod;
        public float PitchDegrees, RollDegrees;
        public int PitchPeriod, RollPeriod;
        public float RollDegreesPerTick, OpenTiltDegrees;
        public int BreathPeriod, BreathLag;

        /// <summary>요 흔들림에 더하는 위상 보정. 기본 위상(Phase+3)을 공전 흔들림(Phase+1)과 맞추려면 -2.</summary>
        public float YawSwayPhase;

        /// <summary>사인에 더하는 위상(라디안). 물체마다 다르게 흔들리게 한다.</summary>
        public float Phase;

        /// <summary>0=닫힘, 1=활짝 열림. 주기 앞 15%는 닫혀 있다가 부드럽게 열려 끝 20%에서 다시 닫힌다(꺾임 없음).</summary>
        // swell가 0.77을 넘으면 활짝 열린 채로 머문다 — 거기를 smoothstep으로 이어 꺾임을 없앤다.
        public double Openness(double tick)
        {
            if (BreathPeriod <= 0) return 0.0;
            double x = (tick - BreathLag) / BreathPeriod;
            double p = x - System.Math.Floor(x);
            double u = System.Math.Min(1.0, System.Math.Max(0.0, (p - 0.15) / 0.8));
            double swell = 0.5 - 0.5 * System.Math.Cos(2.0 * System.Math.PI * u);
            double w = System.Math.Min(1.0, swell / 0.77);
            return w * w * (3.0 - 2.0 * w);
        }

        public static float Sin(double tick, int period, float phase)
        {
            if (period <= 0) return 0f;
            return (float)System.Math.Sin(2.0 * System.Math.PI * tick / period + phase);
        }

        private static double Wrap360(double a) => a - System.Math.Floor(a / 360.0) * 360.0;

        /// <summary>그 틱의 월드 행렬(맵 원점 기준).</summary>
        public Matrix4x4 WorldAt(double tick)
        {
            float open = (float)Openness(tick);
            float r = Mathf.Lerp(OrbitRadius, OpenRadius, open) + OrbitWobble * Sin(tick, OrbitWobblePeriod, Phase);
            double theta = Wrap360(StartDegrees + DegreesPerTick * tick) + SwayDegrees * Sin(tick, SwayPeriod, Phase + 1f);
            float th = (float)(theta * System.Math.PI / 180.0);
            var pos = new Vector3(r * Mathf.Cos(th), Y + Bob * Sin(tick, BobPeriod, Phase + 2f) + OpenLift * open, r * Mathf.Sin(th));
            float yaw = (float)Wrap360(YawStartDegrees + YawDegreesPerTick * tick) + YawSwayDegrees * Sin(tick, YawSwayPeriod, Phase + 3f + YawSwayPhase);
            float pitch = PitchDegrees * Sin(tick, PitchPeriod, Phase + 4f) + OpenTiltDegrees * open;
            float roll = RollDegrees * Sin(tick, RollPeriod, Phase + 5f) + (float)Wrap360(RollDegreesPerTick * tick);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, roll);
            return Matrix4x4.TRS(pos, rot, Vector3.one);
        }
    }
}
