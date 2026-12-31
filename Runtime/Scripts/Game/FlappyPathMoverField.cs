using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 이 판의 "길을 따라 달리는 것" 전부. 자세를 틱으로 세우고, 꼬리 바람이 이 자리에 부는지 답한다.
    /// </summary>
    public class FlappyPathMoverField
    {
        private readonly List<FlappyPathMover> _movers = new List<FlappyPathMover>();

        public int Count => _movers.Count;

        public void Add(FlappyPathMover mover)
        {
            if (mover == null || _movers.Contains(mover))
            {
                return;
            }
            _movers.Add(mover);
        }

        public bool Remove(FlappyPathMover mover) => _movers.Remove(mover);

        /// <summary>
        /// <b>화면에 보이는</b> 열차 자리로 잰 꼬리 바람 세기(0~1). 연출 전용이다 — 남의 새는 조금 옛날 자리에 그려지므로
        /// 틱으로 다시 계산하면 바람 밖에 있는 새에 바람이 붙어 보인다.
        /// </summary>
        public float StrengthSeenAt(float x, float y)
        {
            float best = 0f;
            for (int i = 0; i < _movers.Count; i++)
            {
                var m = _movers[i];
                if (m == null || m.TailWind == false || m.Path == null)
                {
                    continue;
                }
                float rear = m.transform.position.x - m.RearOffset;
                if (rear >= m.WindFromX && rear <= m.WindToX && x >= m.WindFromX)
                {
                    best = Mathf.Max(best, FlappyTailWind.Strength(rear - x, y - m.Path.HeightAt(x)));
                }
            }
            return best;
        }

        /// <summary>이 틱의 자세를 대입한다. 매 틱 다시 계산하므로 누적이 없다.</summary>
        public void PoseForTick(long tick, float tickSeconds)
        {
            bool posed = false;
            for (int i = 0; i < _movers.Count; i++)
            {
                var m = _movers[i];
                if (m == null || m.Path == null)
                {
                    continue;
                }
                PoseAt(m, FlappyPathCurve.XAt(m.StartX, m.LoopLength, m.Offset, m.Speed, tick, tickSeconds),
                       out Vector3 position, out Quaternion rotation);
                m.transform.SetPositionAndRotation(position, rotation);
                posed = true;
            }
            if (posed)
            {
                //  자동 동기화가 꺼져 있다 — 안 부르면 이어지는 sweep·겹침 질의가 옛 자리를 본다.
                Physics.SyncTransforms();
            }
        }

        /// <summary>가운데가 x일 때의 자세. 앞뒤 바퀴가 길에 닿게 기운다.</summary>
        public static void PoseAt(FlappyPathMover m, float x, out Vector3 position, out Quaternion rotation)
        {
            if (m.Axle <= 0f)
            {
                position = new Vector3(x, m.Path.HeightAt(x), 0f);
                rotation = Quaternion.identity;
                return;
            }
            float rear = m.Path.HeightAt(x - m.Axle), front = m.Path.HeightAt(x + m.Axle);
            position = new Vector3(x, (rear + front) * 0.5f, 0f);
            rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(front - rear, m.Axle * 2f) * Mathf.Rad2Deg);
        }

        /// <summary>
        /// 이 틱에 (x, y)의 몸이 꼬리 바람 속인가. 자세가 아니라 틱에서 바로 계산한다.
        /// </summary>
        /// <param name="y">몸 가운데 높이.</param>
        /// <param name="strength">바람 세기 0~1.</param>
        /// <param name="speedCap">이 자리에서 넘지 말아야 할 전진 속도(m/s).</param>
        public bool TryTailWind(float x, float y, long tick, float tickSeconds, out float strength, out float speedCap)
        {
            strength = 0f;
            speedCap = float.MaxValue;
            for (int i = 0; i < _movers.Count; i++)
            {
                var m = _movers[i];
                if (m == null || m.TailWind == false || m.Path == null)
                {
                    continue;
                }
                float rear = FlappyPathCurve.XAt(m.StartX, m.LoopLength, m.Offset, m.Speed, tick, tickSeconds) - m.RearOffset;
                if (rear < m.WindFromX || rear > m.WindToX || x < m.WindFromX)
                {
                    continue;
                }
                float s = FlappyTailWind.Strength(rear - x, y - m.Path.HeightAt(x));
                if (s > strength)
                {
                    strength = s;
                    speedCap = FlappyTailWind.SpeedCap(rear - x, m.Speed);
                }
            }
            return strength > 0f;
        }
    }
}
