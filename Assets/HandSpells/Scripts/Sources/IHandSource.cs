namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Contract for anything that can report hand pose: Quest XR Hands, phone camera, simulator, replay.
    /// Same idea as ICyclingBridge for the pedal: gameplay never talks to a concrete source.
    /// </summary>
    public interface IHandSource
    {
        string SourceName { get; }

        /// <summary>Latest sample for one hand. Returns false (and an untracked sample) if unavailable.</summary>
        bool TryGetHand(HandSide side, out HandSample sample);
    }
}
