using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LOP
{
    /// <summary>
    /// 태풍의 눈(맵 12) 씬의 표시(<see cref="StormBodyAnchor"/>)를 보고, 배치표(<see cref="StormBodyLayout"/>)대로
    /// "태풍에 휩쓸린 물체"를 코드로 세운다. 클·서가 같은 표·같은 순서로 짓는다.
    /// 시뮬이 매 틱 첫머리에 부른다 — 표시가 목록에 들어와 있을 때만 일하므로 맵이 늦게 로드돼도 그때 한 번 세운다.
    /// </summary>
    public static class StormBodyRebuilder
    {
        // 필드별로 "지난번에 본 목록 판본". 같으면 아무것도 훑지 않고 돌아온다(매 틱 불리는 길이라서).
        private sealed class State
        {
            public int Version = -1;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ObstacleField, State> States =
            new System.Runtime.CompilerServices.ConditionalWeakTable<ObstacleField, State>();

        /// <summary>새로 지었으면 true — 부른 쪽이 물리 엔진에 트랜스폼을 반영해야 한다.</summary>
        public static bool EnsureBuilt(ObstacleField obstacles, int mapId, Transform parent = null)
        {
            if (obstacles == null) return false;

            State state = States.GetOrCreateValue(obstacles);
            if (state.Version == obstacles.Version) return false;

            StormBodyAnchor anchor = null;
            bool alreadyBuilt = false;
            for (int i = 0; i < obstacles.All.Count; i++)
            {
                var o = obstacles.All[i];
                if (o is StormBodyVolume v) { if (v != null) alreadyBuilt = true; }
                else if (o is StormBodyAnchor a && a != null && anchor == null) anchor = a;
            }

            //  표시는 장애물이 아니다 — 알리는 일만 하고 목록에서 빠진다.
            if (anchor != null) obstacles.Remove(anchor);
            if (anchor == null || alreadyBuilt)
            {
                state.Version = obstacles.Version;
                return false;
            }

            Scene scene = anchor.gameObject.scene;
            //  뿌리 하나 아래에 모아 맵 씬과 함께 내려가게 한다 — 안 그러면 다음 판에 유령 콜라이더가 남는다.
            var root = new GameObject("StormBodies");
            if (parent != null) root.transform.SetParent(parent, false);
            else if (scene.IsValid() && scene.isLoaded) SceneManager.MoveGameObjectToScene(root, scene);
            parent = root.transform;

            int layer = LayerMask.NameToLayer("Default");
            foreach (StormBodySpec spec in StormBodyLayout.ForMap(mapId))
            {
                var go = new GameObject(spec.Name) { layer = layer };
                go.transform.SetParent(parent, false);
                var volume = go.AddComponent<StormBodyVolume>();
                volume.Motion = spec.Motion;
                volume.Parts = spec.Parts.ToArray();
                volume.Island = spec.Island;
                volume.Mass = spec.Mass;
                volume.Field = obstacles;

                foreach (StormBodyPart part in spec.Parts)
                {
                    AddCollider(go.transform, layer, part, spec.Island);
                }
                volume.Pose(0);
                obstacles.Add(volume);
            }
            state.Version = obstacles.Version;
            return true;
        }

        private static void AddCollider(Transform owner, int layer, StormBodyPart part, StormIslandShape? island)
        {
            if (part.Shape == StormBodyShape.None) return;

            var child = new GameObject("Part_" + part.Kind) { layer = layer };
            child.transform.SetParent(owner, false);
            child.transform.localPosition = part.Center;
            child.transform.localRotation = part.Rotation;
            switch (part.Shape)
            {
                case StormBodyShape.Box:
                    child.AddComponent<BoxCollider>().size = part.Size;
                    break;
                case StormBodyShape.Capsule:
                    var capsule = child.AddComponent<CapsuleCollider>();
                    capsule.direction = 1;
                    capsule.radius = part.Size.x;
                    capsule.height = part.Size.y;
                    break;
                case StormBodyShape.Sphere:
                    child.AddComponent<SphereCollider>().radius = part.Size.x;
                    break;
                case StormBodyShape.IslandMesh:
                    if (island.HasValue)
                    {
                        var mc = child.AddComponent<MeshCollider>();
                        mc.convex = false;
                        var mesh = StormIsland.BuildMesh(island.Value);
                        mc.sharedMesh = mesh;
                        child.AddComponent<StormBodyMeshOwner>().Mesh = mesh;
                    }
                    break;
            }
        }
    }
}
