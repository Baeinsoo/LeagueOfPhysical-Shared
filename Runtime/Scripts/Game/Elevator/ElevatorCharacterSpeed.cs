using GameFramework.World;

namespace LOP.Elevator
{
    /// <summary>이 모드의 걷기 속도를 스탯 MoveSpeed로 못 박는다. 서버·클라가 몸을 만들 때 같이 부른다.</summary>
    public static class ElevatorCharacterSpeed
    {
        public static void Apply(Entity entity)
        {
            var stats = entity.Get<Stats>();
            if (stats == null)
            {
                stats = new Stats();
                entity.Add(stats);
            }
            stats.BaseStats[(int)EntityStatType.MoveSpeed] = ElevatorConfig.MoveSpeed;
        }
    }
}
