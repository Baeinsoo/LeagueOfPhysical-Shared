using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 이 판의 박자 움직임 전부. <see cref="FlappyLiftField"/>와 같은 꼴 — 각자 자기 자세만 대입하므로 순서가 결과를 안 바꾼다.
    /// </summary>
    public class FlappyCycleMoverField
    {
        private readonly List<FlappyCycleMover> _movers = new List<FlappyCycleMover>();

        public int Count => _movers.Count;

        public void Add(FlappyCycleMover mover)
        {
            if (mover == null || _movers.Contains(mover))
            {
                return;
            }
            _movers.Add(mover);
        }

        public bool Remove(FlappyCycleMover mover) => _movers.Remove(mover);

        /// <summary>이 틱의 자세를 대입한다. 매 틱 다시 계산하므로 누적이 없다.</summary>
        public void PoseForTick(long tick, float tickSeconds)
        {
            bool posed = false;
            for (int i = 0; i < _movers.Count; i++)
            {
                var m = _movers[i];
                if (m == null || m.Body == null)
                {
                    continue;
                }
                Vector3 p = m.Body.localPosition;
                float y = FlappyCycleCurve.OffsetAt(m.Keys, m.Period, m.PhaseSeconds, tick, tickSeconds);
                m.Body.localPosition = new Vector3(p.x, y, p.z);
                int wheels = Mathf.Min(m.Wheels.Length, m.WheelSpeeds.Length);
                for (int w = 0; w < wheels; w++)
                {
                    if (m.Wheels[w] != null)
                    {
                        m.Wheels[w].localRotation = Quaternion.Euler(0f, 0f, FlappyCycleCurve.AngleAt(m.WheelSpeeds[w], tick, tickSeconds));
                    }
                }
                posed = true;
            }
            if (posed)
            {
                //  자동 동기화가 꺼져 있다 — 안 부르면 이어지는 sweep·겹침 질의가 옛 자리를 본다.
                Physics.SyncTransforms();
            }
        }
    }
}
