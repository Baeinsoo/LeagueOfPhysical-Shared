using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LOP
{
    /// <summary>
    /// 태풍의 눈(맵 12)에서 굽어 둔 옛 큰 장애물(원판·풍차·조리개)과 레이저를 치우고,
    /// 배치표(<see cref="StormBodyLayout"/>)대로 "태풍에 휩쓸린 물체"를 코드로 세운다. 클·서가 같은 표·같은 순서로 짓는다.
    /// 시뮬이 매 틱 첫머리에 부른다 — 옛 장애물이 목록에 들어와 있을 때만 일하므로 맵이 늦게 로드돼도 그때 한 번 교체된다.
    /// </summary>
    public static class StormBodyRebuilder
    {
        /// <summary>맵 굽기 표가 쓰는 옛 장애물 이름의 앞머리.</summary>
        public static bool IsReplacedName(string name)
            => name != null && (name.StartsWith("Disc_") || name.StartsWith("Mill_") || name.StartsWith("Iris_"));

        // 필드별로 "지난번에 본 목록 판본". 같으면 아무것도 새로 만들거나 훑지 않고 돌아온다(매 틱 불리는 길이라서).
        private sealed class State
        {
            public bool Built;
            public int Version = -1;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ObstacleField, State> States =
            new System.Runtime.CompilerServices.ConditionalWeakTable<ObstacleField, State>();

        /// <summary>새로 지었으면 true — 부른 쪽이 물리 엔진에 트랜스폼을 반영해야 한다.</summary>
        public static bool EnsureBuilt(ObstacleField obstacles, LaserField lasers, int mapId, Transform parent = null)
        {
            if (obstacles == null) return false;

            State state = States.GetOrCreateValue(obstacles);
            if (state.Built && state.Version == obstacles.Version)
            {
                if (lasers != null && lasers.All.Count > 0) lasers.Clear();
                return false;
            }

            List<IPosedObstacle> olds = null;
            bool alreadyBuilt = false;
            for (int i = 0; i < obstacles.All.Count; i++)
            {
                var o = obstacles.All[i];
                if (o is StormBodyVolume v) { if (v != null) alreadyBuilt = true; }
                else if (o is Component c && c != null && IsReplacedName(c.gameObject.name))
                {
                    if (olds == null) olds = new List<IPosedObstacle>();
                    olds.Add(o);
                }
            }

            //  한 번 지은 뒤에 늦게 등록된 레이저·옛 장애물은 치우기만 한다(다시 짓지 않는다).
            if (alreadyBuilt && lasers != null && lasers.All.Count > 0) lasers.Clear();
            if (olds == null)
            {
                state.Built = alreadyBuilt;
                state.Version = obstacles.Version;
                return false;
            }

            Scene scene = ((Component)olds[0]).gameObject.scene;
            foreach (var old in olds)
            {
                obstacles.Remove(old);
                var go = ((Component)old).gameObject;
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) col.enabled = false;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            }
            lasers?.Clear();
            if (alreadyBuilt)
            {
                state.Built = true;
                state.Version = obstacles.Version;
                return false;
            }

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
            state.Built = true;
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
