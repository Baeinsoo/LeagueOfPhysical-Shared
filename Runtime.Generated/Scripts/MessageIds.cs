
namespace LOP
{
    public static class MessageIds
    {
        public const ushort WorldEventBatchToC             = 1;
        public const ushort MatchEndedToC                  = 2;
        public const ushort PanchigiStrikeToS              = 3;
        public const ushort EntityDespawnToC               = 4;
        public const ushort EntitySnapsToC                 = 5;
        public const ushort EntitySpawnToC                 = 6;
        public const ushort GameInfoToC                    = 7;
        public const ushort GameInfoToS                    = 8;
        public const ushort InputSequenceToC               = 9;
        public const ushort InputCommandToS                = 10;
        public const ushort StatAllocationToC              = 11;
        public const ushort StatAllocationToS              = 12;
        public const ushort UserEntitySnapToC              = 13;
        public const ushort InputTimingToC                 = 14;
        public const ushort PanchigiStateToC               = 15;
        public const ushort MatchStartToC                  = 16;
        public const ushort MatchReadyToS                  = 17;
        public const ushort EntityInputsToC                = 18;
        public const ushort ArcheryStateToC                = 19;
        public const ushort DodgeStateToC                  = 20;
        public const ushort PlayerPresenceToC              = 21;
        public const ushort LeaveMatchToC                  = 22;
        public const ushort LeaveMatchToS                  = 23;
        public const ushort MountedArcheryStateToC         = 24;
        public const ushort KnockbackStateToC              = 25;
        // 26은 옛 TriGrabStateToC(회전판)가 쓰던 번호다. 다른 ID가 밀리지 않게 비워 둔다.
        public const ushort TriGrabRingStateToC            = 27;
        public const ushort TriGrabCardsToC                = 28;
        public const ushort BrickWallStateToC              = 29;
        public const ushort PalmTrainingStateToC           = 30;
    }
}
