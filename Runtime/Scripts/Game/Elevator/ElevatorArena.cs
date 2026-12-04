using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LOP.Elevator
{
    /// <summary>
    /// 맵은 빌려 온 FlapWangMap(바닥 평면 하나뿐)이다. 복도 벽·엘리베이터 칸·문은 불러온 뒤 상자 콜라이더로 코드에서 짓는다.
    /// 벽은 클라 예측 이동도 부딪히는 콜라이더라 클·서가 꼭 같이 불러야 한다. 여러 번 불러도 결과가 같다.
    /// 겉모습은 클라가 따로 그린다 — 여기서 짓는 것은 보이지 않는 콜라이더뿐이다.
    /// </summary>
    public static class ElevatorArena
    {
        public const string MapSceneName = "FlapWangMap";
        public const string RootName = "ElevatorArena";
        /// <summary>맵의 바닥 평면 루트 이름. 클라가 겉모습을 입힐 때 쓴다(지금은 클라만 읽는다).</summary>
        public const string MapFloorRootName = "Plane";
        public const float WallHeight = 1.5f, CarWallHeight = 2.4f, WallThickness = 0.5f;

        /// <summary>맵 행의 씬 경로("…/FlapWangMap.unity")에서 씬 이름을 뽑는다. 비었으면 기본 상수.</summary>
        public static string SceneNameFromPath(string scenePath)
        {
            if (string.IsNullOrWhiteSpace(scenePath)) return MapSceneName;
            string name = System.IO.Path.GetFileNameWithoutExtension(scenePath);
            return string.IsNullOrEmpty(name) ? MapSceneName : name;
        }

        /// <summary>맵이 아직이면 false — 다음에 다시 부른다. 씬 이름은 현재 맵 행에서 뽑아 넘기고, 없으면 기본 상수를 쓴다.</summary>
        public static bool Apply(ElevatorDoors doors, string mapSceneName = null)
        {
            var map = SceneManager.GetSceneByName(string.IsNullOrEmpty(mapSceneName) ? MapSceneName : mapSceneName);
            if (!map.IsValid() || !map.isLoaded) return false;
            var root = Fit(map.GetRootGameObjects(), doors);
            if (root != null && root.scene != map) SceneManager.MoveGameObjectToScene(root, map);
            Physics.SyncTransforms();
            return true;
        }

        /// <summary>경기장 루트를 찾아 문을 묶고, 없으면 지어서 돌려준다. 맵 씬으로 옮기는 것은 부른 쪽 몫이다.</summary>
        public static GameObject Fit(IReadOnlyList<GameObject> roots, ElevatorDoors doors)
        {
            GameObject arena = null;
            foreach (var r in roots)
            {
                if (r != null && r.name == RootName) { arena = r; break; }
            }
            if (arena == null) arena = Build();
            if (doors != null)
            {
                var d0 = arena.transform.Find("Door0");
                var d1 = arena.transform.Find("Door1");
                doors.Bind(d0 != null ? d0.GetComponent<Collider>() : null, d1 != null ? d1.GetComponent<Collider>() : null);
            }
            return arena;
        }

        static GameObject Build()
        {
            var root = new GameObject(RootName);
            float t = WallThickness;

            // 복도 바깥 벽: 남·서·동. 모서리가 틈 없이 만나게 남쪽이 양 끝을 덮는다.
            Wall(root, "WallSouth", ElevatorLayout.HallMinX - t, ElevatorLayout.HallMaxX + t, ElevatorLayout.HallMinZ - t, ElevatorLayout.HallMinZ, WallHeight);
            Wall(root, "WallWest", ElevatorLayout.HallMinX - t, ElevatorLayout.HallMinX, ElevatorLayout.HallMinZ, ElevatorLayout.WallMinZ, WallHeight);
            Wall(root, "WallEast", ElevatorLayout.HallMaxX, ElevatorLayout.HallMaxX + t, ElevatorLayout.HallMinZ, ElevatorLayout.WallMinZ, WallHeight);

            // 복도 위 벽: 두 문 자리(칸 양쪽에서 문틀만큼 들어간 곳)만 비운다.
            var c0 = ElevatorLayout.Car(0);
            var c1 = ElevatorLayout.Car(1);
            float z0 = ElevatorLayout.WallMinZ, z1 = ElevatorLayout.WallMaxZ;
            Wall(root, "WallTopLeft", ElevatorLayout.HallMinX - t, c0.MinX + ElevatorLayout.Jamb, z0, z1, WallHeight);
            Wall(root, "WallTopMid", c0.MaxX - ElevatorLayout.Jamb, c1.MinX + ElevatorLayout.Jamb, z0, z1, WallHeight);
            Wall(root, "WallTopRight", c1.MaxX - ElevatorLayout.Jamb, ElevatorLayout.HallMaxX + t, z0, z1, WallHeight);

            // 칸: 옆벽 둘과 뒷벽은 칸 바깥쪽에 붙인다(걷는 폭이 x 범위 그대로).
            for (int car = 0; car < ElevatorConfig.Cars; car++)
            {
                var r = ElevatorLayout.Car(car);
                Wall(root, "CarSideA" + car, r.MinX - t, r.MinX, ElevatorLayout.CarMinZ, ElevatorLayout.CarMaxZ + t, CarWallHeight);
                Wall(root, "CarSideB" + car, r.MaxX, r.MaxX + t, ElevatorLayout.CarMinZ, ElevatorLayout.CarMaxZ + t, CarWallHeight);
                Wall(root, "CarBack" + car, r.MinX, r.MaxX, ElevatorLayout.CarMaxZ, ElevatorLayout.CarMaxZ + t, CarWallHeight);
                float dMin = r.MinX + ElevatorLayout.Jamb, dMax = r.MaxX - ElevatorLayout.Jamb;
                Wall(root, "Door" + car, dMin, dMax, z0, z1, CarWallHeight);
            }
            return root;
        }

        // 바닥 XZ 범위로 주는 상자. 크기는 콜라이더에만 두고 배율은 1이다.
        static void Wall(GameObject root, string name, float minX, float maxX, float minZ, float maxZ, float height)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3((minX + maxX) * 0.5f, height * 0.5f, (minZ + maxZ) * 0.5f);
            go.AddComponent<BoxCollider>().size = new Vector3(maxX - minX, height, maxZ - minZ);
        }
    }
}
