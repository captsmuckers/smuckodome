namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>SMUCKODOME SPEEDWAY (Core <see cref="SmuckoDome.Core.Kart.CourtTrack"/>, track id "court"): the bare circuit for
    /// now, its grass and its road; the grand prix round it comes next.</summary>
    public sealed partial class SpeedwayView : KitView
    {
        protected override void BuildScene()
        {
            BuildGround();
            BuildFlatRoad(Asphalt, true);
        }
    }
}
