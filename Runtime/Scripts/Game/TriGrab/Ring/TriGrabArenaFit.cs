using UnityEngine;
using UnityEngine.SceneManagement;

namespace LOP.TriGrab
{
    /// <summary>
    /// 맵(아트 레포)의 바깥 벽은 예전 경기장 크기(안쪽 면 9.9 m)로 구워져 있다. V32 시안 비율로 둘레길을 좁히려고
    /// 맵을 불러온 뒤 클·서가 같은 식으로 벽 조각을 안쪽(<see cref="TriGrabConfig.ArenaOuterRadius"/>)으로 옮긴다.
    /// 벽은 클라 예측 이동도 부딪히는 콜라이더라 양쪽이 꼭 같이 불러야 한다. 여러 번 불러도 결과가 같다.
    /// </summary>
    public static class TriGrabArenaFit
    {
        public const string MapSceneName = "TriGrabMap";
        private const string OuterWallRoot = "OuterWall";
        private const float WallThickness = 0.5f;

        /// <summary>맵이 아직 안 올라왔으면 false — 다음에 다시 부른다.</summary>
        public static bool Apply()
        {
            var map = SceneManager.GetSceneByName(MapSceneName);
            if (!map.IsValid() || !map.isLoaded) return false;
            foreach (var root in map.GetRootGameObjects())
            {
                if (root.name != OuterWallRoot) continue;
                float center = TriGrabConfig.ArenaOuterRadius + WallThickness * 0.5f;
                foreach (Transform segment in root.transform)
                {
                    var p = segment.localPosition;
                    var flat = new Vector2(p.x, p.z);
                    float r = flat.magnitude;
                    if (r < 1e-3f || Mathf.Abs(r - center) < 1e-4f) continue;
                    //  조각 길이(로컬 x)도 반지름 비율만큼 줄여야 고리가 겹치지도 벌어지지도 않는다.
                    var s = segment.localScale;
                    s.x *= center / r;
                    segment.localScale = s;
                    var dir = flat / r;
                    segment.localPosition = new Vector3(dir.x * center, p.y, dir.y * center);
                }
                Physics.SyncTransforms();
                return true;
            }
            return false;
        }
    }
}
