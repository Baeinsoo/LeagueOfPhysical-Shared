using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class SkydiveObstacleTests
    {
        [Test]
        public void 장애물_모음은_한_번만_담는다()
        {
            var go = new GameObject("anchor");
            try
            {
                var s = go.AddComponent<StormBodyAnchor>();
                var field = new ObstacleField();
                field.Add(s);
                field.Add(s);
                Assert.AreEqual(1, field.All.Count);
                field.Remove(s);
                Assert.AreEqual(0, field.All.Count);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
