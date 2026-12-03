using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LOP.TriGrab
{
    /// <summary>
    /// 맵(아트 레포 TriGrabMap)은 원형 경기장으로 구워져 있다. 맵은 고치지 않고, 불러온 뒤 원형 조각을 끄고
    /// 트랙 울타리·바깥 벽을 상자 콜라이더로 코드에서 짓는다(<see cref="TriGrabTrack"/>).
    /// 벽은 클라 예측 이동도 부딪히는 콜라이더라 클·서가 꼭 같이 불러야 한다. 여러 번 불러도 결과가 같다.
    /// 겉모습(길·잔디 그림)은 클라가 따로 그린다 — 여기서 짓는 것은 보이지 않는 콜라이더뿐이다.
    /// </summary>
    public static class TriGrabArenaFit
    {
        public const string MapSceneName = "TriGrabMap";
        public const string TrackRootName = "TrackWalls";
        public const string FloorPieceName = "TrackFloor";
        /// <summary>반원 하나를 나누는 조각 수.</summary>
        public const int ArcSegments = 24;

        const string FloorRoot = "Floor";
        static readonly string[] HiddenRoots = { "ArenaLook", "InnerFence", "OuterWall" };

        const float FenceHeight = 0.4f;
        const float WallHeight = 1.5f;
        const float WallThickness = 0.5f;
        const float FloorThickness = 0.5f;
        // 바깥 벽 조각을 이만큼 길게 해 이음매에 틈이 없게 한다(벽 뒤쪽으로만 겹친다).
        const float WallSeamOverlap = 0.05f;

        /// <summary>맵이 아직 안 올라왔으면 false — 다음에 다시 부른다.</summary>
        public static bool Apply()
        {
            var map = SceneManager.GetSceneByName(MapSceneName);
            if (!map.IsValid() || !map.isLoaded) return false;
            var built = Fit(map.GetRootGameObjects());
            if (built != null) SceneManager.MoveGameObjectToScene(built, map);
            Physics.SyncTransforms();
            return true;
        }

        /// <summary>
        /// 맵 루트들을 트랙용으로 바꾼다. 원형 조각을 끄고, 트랙 벽 루트가 없으면 지어서 돌려준다(이미 있으면 null).
        /// 맵 씬으로 옮기는 것은 부른 쪽 몫이다.
        /// </summary>
        public static GameObject Fit(IReadOnlyList<GameObject> roots)
        {
            bool hasTrack = false;
            foreach (var root in roots)
            {
                if (root == null) continue;
                if (root.name == TrackRootName) hasTrack = true;
                else if (root.name == FloorRoot)
                {
                    // 바닥 콜라이더는 남기고 둥근 그림만 끈다.
                    var r = root.GetComponent<Renderer>();
                    if (r != null) r.enabled = false;
                }
                else if (System.Array.IndexOf(HiddenRoots, root.name) >= 0) root.SetActive(false);
            }
            return hasTrack ? null : Build();
        }

        static GameObject Build()
        {
            var root = new GameObject(TrackRootName);
            float h = TriGrabTrack.HalfLength;
            float fence = TriGrabTrack.FenceOuter, fenceT = TriGrabConfig.FenceThickness;
            float wall = TriGrabTrack.WallInner;

            // 맵 바닥(지름 21 m 원기둥)이 트랙 끝을 다 못 덮어 상자 바닥을 깐다. 윗면 높이 0.
            float fx = h + wall + WallThickness + 0.5f, fz = wall + WallThickness + 0.5f;
            Box(root, FloorPieceName, new Vector3(0f, -FloorThickness / 2f, 0f), 0f, new Vector3(2f * fx, FloorThickness, 2f * fz));

            // 곧은 쪽: 위·아래 울타리와 바깥 벽.
            for (int side = -1; side <= 1; side += 2)
            {
                Box(root, "FenceStraight", new Vector3(0f, FenceHeight / 2f, side * (fence - fenceT / 2f)), 0f,
                    new Vector3(2f * h, FenceHeight, fenceT));
                Box(root, "WallStraight", new Vector3(0f, WallHeight / 2f, side * (wall + WallThickness / 2f)), 0f,
                    new Vector3(2f * h + 2f * WallSeamOverlap, WallHeight, WallThickness));
            }

            // 둥근 끝: 반원을 조각으로. 울타리는 바깥 면 꼭짓점이 반지름 위에(길로 안 튀어나오게),
            // 바깥 벽은 안쪽 면 가운데가 반지름 위에(길을 안 좁히게) 놓는다.
            float step = Mathf.PI / ArcSegments;
            float fenceFace = fence * Mathf.Cos(step / 2f), fenceHalf = fence * Mathf.Sin(step / 2f);
            float wallHalf = wall * Mathf.Tan(step / 2f) + WallSeamOverlap;
            for (int end = -1; end <= 1; end += 2)
            {
                for (int i = 0; i < ArcSegments; i++)
                {
                    // 그 끝의 바깥쪽 반원(−90°..90°).
                    float a = -Mathf.PI / 2f + (i + 0.5f) * step;
                    var dir = new Vector2(end * Mathf.Cos(a), Mathf.Sin(a));
                    float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                    var c = new Vector2(end * h, 0f);
                    var fp = c + dir * (fenceFace - fenceT / 2f);
                    Box(root, "FenceArc", new Vector3(fp.x, FenceHeight / 2f, fp.y), yaw, new Vector3(2f * fenceHalf, FenceHeight, fenceT));
                    var wp = c + dir * (wall + WallThickness / 2f);
                    Box(root, "WallArc", new Vector3(wp.x, WallHeight / 2f, wp.y), yaw, new Vector3(2f * wallHalf, WallHeight, WallThickness));
                }
            }
            return root;
        }

        // 로컬 z가 바깥 방향을 보게 돌린 상자. 크기는 콜라이더에만 준다(배율 1).
        static void Box(GameObject root, string name, Vector3 pos, float yaw, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<BoxCollider>().size = size;
        }
    }
}
