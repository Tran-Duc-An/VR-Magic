using System;

namespace LHAN.Audio
{
    public enum MusicEvent
    {
        EnterHub,
        BoonScreen,
        BoonClosed,
        FloorExplore,
        CombatStarted,
        RoomCleared,
        ShopEntered,
        SpecialRoomEntered,
        RoomLeft,
        BossIntro,
        Victory,
        Death,
        Pause,
        Resume
    }

    public struct MusicDirective
    {
        public readonly string TrackKey;
        public readonly float FadeOutSeconds;
        public readonly float FadeInSeconds;
        public readonly bool IsVictory;
        public readonly bool IsPause;
        public readonly bool IsResume;

        public MusicDirective(string trackKey, float fadeOutSeconds, float fadeInSeconds,
            bool isVictory = false, bool isPause = false, bool isResume = false)
        {
            TrackKey = trackKey;
            FadeOutSeconds = fadeOutSeconds;
            FadeInSeconds = fadeInSeconds;
            IsVictory = isVictory;
            IsPause = isPause;
            IsResume = isResume;
        }
    }

    public sealed class MusicDirector
    {
        private readonly AudioManager audio;
        private string boonResumeTrack;
        private int boonResumeSamples;

        internal MusicDirector(AudioManager audioManager)
        {
            audio = audioManager;
        }

        public static MusicDirective Resolve(MusicEvent musicEvent, int floorIndex = 1, string bossTrackKey = null)
        {
            floorIndex = floorIndex < 1 ? 1 : floorIndex;
            switch (musicEvent)
            {
                case MusicEvent.EnterHub: return new MusicDirective("Music_Hub", 1.5f, 1.5f);
                case MusicEvent.BoonScreen: return new MusicDirective("Music_Boon", 0.8f, 0.8f);
                case MusicEvent.BoonClosed: return new MusicDirective(null, 0.8f, 0.8f);
                case MusicEvent.FloorExplore: return new MusicDirective("Music_F" + floorIndex + "_Explore", 1.5f, 1.5f);
                case MusicEvent.CombatStarted:
                    return new MusicDirective("Music_F" + floorIndex + "_Combat", 0.75f, 0.75f);
                case MusicEvent.RoomCleared: return new MusicDirective("Music_F" + floorIndex + "_Explore", 2f, 2f);
                case MusicEvent.ShopEntered: return new MusicDirective("Music_Shop", 1f, 1f);
                case MusicEvent.SpecialRoomEntered: return new MusicDirective("Music_Special", 1f, 1f);
                case MusicEvent.RoomLeft: return new MusicDirective("Music_F" + floorIndex + "_Explore", 1f, 1f);
                case MusicEvent.BossIntro:
                    return new MusicDirective(string.IsNullOrEmpty(bossTrackKey)
                        ? (floorIndex >= 3 ? "Music_Boss_Hexley" : "Music_Boss_Rattlebones")
                        : bossTrackKey, 0.3f, 0f);
                case MusicEvent.Victory: return new MusicDirective("Music_Victory", 0f, 1f, isVictory: true);
                case MusicEvent.Death: return new MusicDirective("Music_Death", 0.5f, 1f);
                case MusicEvent.Pause: return new MusicDirective(null, 0.3f, 0.3f, isPause: true);
                case MusicEvent.Resume: return new MusicDirective(null, 0.3f, 0.3f, isResume: true);
                default: throw new ArgumentOutOfRangeException(nameof(musicEvent), musicEvent, "Unknown music event.");
            }
        }

        internal void Handle(MusicEvent musicEvent, int floorIndex, string bossTrackKey)
        {
            if (musicEvent == MusicEvent.BoonScreen)
            {
                boonResumeTrack = audio.CurrentMusic;
                boonResumeSamples = audio.CurrentMusicTimeSamples;
            }

            var directive = Resolve(musicEvent, floorIndex, bossTrackKey);
            if (directive.IsPause)
            {
                audio.SetPaused(true);
                return;
            }
            if (directive.IsResume)
            {
                audio.SetPaused(false);
                return;
            }
            if (directive.IsVictory)
            {
                audio.StartVictorySequence();
                return;
            }
            if (musicEvent == MusicEvent.BoonClosed)
            {
                if (!string.IsNullOrEmpty(boonResumeTrack))
                    audio.PlayTrack(boonResumeTrack, directive.FadeOutSeconds, directive.FadeInSeconds, boonResumeSamples);
                boonResumeTrack = null;
                boonResumeSamples = 0;
                return;
            }
            audio.PlayTrack(directive.TrackKey, directive.FadeOutSeconds, directive.FadeInSeconds);
        }
    }
}
