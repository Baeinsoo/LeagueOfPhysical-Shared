using UnityEngine;

namespace LOP
{
    public class MessageInitializer
    {
        [RuntimeInitializeOnLoadMethod]
        private static void Initialize()
        {
            MessageFactory.RegisterCreator(MessageIds.ArcheryStateToC, () => new ArcheryStateToC());
            MessageFactory.RegisterCreator(MessageIds.BrickWallStateToC, () => new BrickWallStateToC());
            MessageFactory.RegisterCreator(MessageIds.DodgeStateToC, () => new DodgeStateToC());
            MessageFactory.RegisterCreator(MessageIds.EntityDespawnToC, () => new EntityDespawnToC());
            MessageFactory.RegisterCreator(MessageIds.EntityInputsToC, () => new EntityInputsToC());
            MessageFactory.RegisterCreator(MessageIds.EntitySnapsToC, () => new EntitySnapsToC());
            MessageFactory.RegisterCreator(MessageIds.EntitySpawnToC, () => new EntitySpawnToC());
            MessageFactory.RegisterCreator(MessageIds.GameInfoToC, () => new GameInfoToC());
            MessageFactory.RegisterCreator(MessageIds.GameInfoToS, () => new GameInfoToS());
            MessageFactory.RegisterCreator(MessageIds.InputCommandToS, () => new InputCommandToS());
            MessageFactory.RegisterCreator(MessageIds.InputSequenceToC, () => new InputSequenceToC());
            MessageFactory.RegisterCreator(MessageIds.InputTimingToC, () => new InputTimingToC());
            MessageFactory.RegisterCreator(MessageIds.KnockbackStateToC, () => new KnockbackStateToC());
            MessageFactory.RegisterCreator(MessageIds.LeaveMatchToC, () => new LeaveMatchToC());
            MessageFactory.RegisterCreator(MessageIds.LeaveMatchToS, () => new LeaveMatchToS());
            MessageFactory.RegisterCreator(MessageIds.MatchEndedToC, () => new MatchEndedToC());
            MessageFactory.RegisterCreator(MessageIds.MatchReadyToS, () => new MatchReadyToS());
            MessageFactory.RegisterCreator(MessageIds.MatchStartToC, () => new MatchStartToC());
            MessageFactory.RegisterCreator(MessageIds.MountedArcheryStateToC, () => new MountedArcheryStateToC());
            MessageFactory.RegisterCreator(MessageIds.PalmTrainingStateToC, () => new PalmTrainingStateToC());
            MessageFactory.RegisterCreator(MessageIds.PanchigiStateToC, () => new PanchigiStateToC());
            MessageFactory.RegisterCreator(MessageIds.PanchigiStrikeToS, () => new PanchigiStrikeToS());
            MessageFactory.RegisterCreator(MessageIds.PlayerPresenceToC, () => new PlayerPresenceToC());
            MessageFactory.RegisterCreator(MessageIds.StatAllocationToC, () => new StatAllocationToC());
            MessageFactory.RegisterCreator(MessageIds.StatAllocationToS, () => new StatAllocationToS());
            MessageFactory.RegisterCreator(MessageIds.TriGrabCardsToC, () => new TriGrabCardsToC());
            MessageFactory.RegisterCreator(MessageIds.TriGrabRingStateToC, () => new TriGrabRingStateToC());
            MessageFactory.RegisterCreator(MessageIds.UserEntitySnapToC, () => new UserEntitySnapToC());
            MessageFactory.RegisterCreator(MessageIds.WorldEventBatchToC, () => new WorldEventBatchToC());
        }
    }
}
