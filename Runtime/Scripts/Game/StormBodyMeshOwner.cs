using UnityEngine;

namespace LOP
{
    /// <summary>땅덩이 콜라이더용으로 만든 메시를 물체가 사라질 때 같이 지운다.</summary>
    [ExecuteAlways]
    public class StormBodyMeshOwner : MonoBehaviour
    {
        public Mesh Mesh;

        private void OnDestroy()
        {
            if (Mesh == null) return;
            if (Application.isPlaying) Destroy(Mesh);
            else DestroyImmediate(Mesh);
        }
    }
}
