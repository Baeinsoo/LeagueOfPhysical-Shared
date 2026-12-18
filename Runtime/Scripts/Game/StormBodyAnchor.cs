using GameFramework;
using UnityEngine;
using VContainer;

namespace LOP
{
    /// <summary>
    /// 태풍의 눈 맵 씬에 하나 두는 표시. 맵이 불러와지면 장애물 목록에 들어와 "이제 휩쓸린 물체를 세울 때"를 알리고,
    /// 세운 물체를 이 씬에 붙여 맵과 함께 내려가게 한다(<see cref="StormBodyRebuilder"/>). 세운 뒤엔 목록에서 빠진다.
    /// </summary>
    [SceneInjectMonoBehaviour]
    public class StormBodyAnchor : MonoBehaviour, IPosedObstacle
    {
        private ObstacleField field;

        public void Pose(double tick)
        {
        }

        [Inject]
        public void Construct(ObstacleField field)
        {
            this.field = field;
            field.Add(this);
        }

        //  라운드마다 맵을 다시 로드한다 — 안 빼면 다음 판에 낡은 표시가 남는다.
        private void OnDestroy() => field?.Remove(this);
    }
}
