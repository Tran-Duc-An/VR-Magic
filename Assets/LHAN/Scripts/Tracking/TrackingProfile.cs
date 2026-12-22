using UnityEngine;

namespace LHAN.Tracking
{
    [CreateAssetMenu(menuName = "LHAN/Tracking Profile")]
    public sealed class TrackingProfile : ScriptableObject
    {
        [System.Serializable]
        public struct Entry
        {
            public TrackingSourceKind kind;
            public TrackingChannels channels;
            public int priority;
        }

        public Entry[] sources = System.Array.Empty<Entry>();
        public string ProfileName = "Profile_KeyboardOnly";
        public string videoPath;
        public string crankUrl = "http://localhost:8765/latest";
        public int dataPort = 5070, controlPort = 5071, previewPort = 5072;

        public static TrackingProfile CreateRuntime(Entry[] entries, string video = null, string crank = null, string profileName = null)
        {
            var profile = CreateInstance<TrackingProfile>();
            profile.sources = entries ?? System.Array.Empty<Entry>();
            if (!string.IsNullOrEmpty(video)) profile.videoPath = video;
            if (!string.IsNullOrEmpty(crank)) profile.crankUrl = crank;
            if (!string.IsNullOrEmpty(profileName)) profile.ProfileName = profileName;
            return profile;
        }

        public static TrackingProfile CreateLiveRig()
            => CreateRuntime(new[]
            {
                new Entry { kind = TrackingSourceKind.VisionCamera, channels = TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands, priority = 20 },
                new Entry { kind = TrackingSourceKind.CrankHttp, channels = TrackingChannels.Crank, priority = 20 },
                new Entry { kind = TrackingSourceKind.KeyboardMouse, channels = TrackingChannels.Crank | TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands, priority = 0 }
            }, profileName: "Profile_LiveRig");

        public static TrackingProfile CreateVideoSim(string path)
            => CreateRuntime(new[]
            {
                new Entry { kind = TrackingSourceKind.VisionVideo, channels = TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands, priority = 20 },
                new Entry { kind = TrackingSourceKind.KeyboardMouse, channels = TrackingChannels.Crank | TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands, priority = 0 }
            }, video: path, profileName: "Profile_VideoSim");

        public static TrackingProfile CreateRecording(string path)
            => CreateRuntime(new[]
            {
                new Entry { kind = TrackingSourceKind.Recording, channels = TrackingChannels.Crank | TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands, priority = 20 },
                new Entry { kind = TrackingSourceKind.KeyboardMouse, channels = TrackingChannels.Crank | TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands, priority = 0 }
            }, video: path, profileName: "Profile_Recording");

        public static TrackingProfile CreateKeyboardOnly()
            => CreateRuntime(new[]
            {
                new Entry { kind = TrackingSourceKind.KeyboardMouse, channels = TrackingChannels.Crank | TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands, priority = 0 }
            }, profileName: "Profile_KeyboardOnly");
    }
}
