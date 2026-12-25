using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Looks up recorded clips in <see cref="VfxLibrary.sounds"/> before the procedural ones are used.</summary>
    public static partial class ProceduralAudio
    {
        /// <summary>Loops that exist only as recordings: silent without a clip.</summary>
        private static bool IsRecordedOnly(SfxKind kind) =>
            kind == SfxKind.Travel || kind == SfxKind.Stream || kind == SfxKind.Burning;

        /// <summary>The entry for this kind: the element's own first, then the shared one. Null when there is none.</summary>
        public static SfxClips Find(SfxKind kind, ElementDef element)
        {
            var sounds = VfxArt.Lib != null ? VfxArt.Lib.sounds : null;
            if (sounds == null) return null;
            SfxClips shared = null;
            foreach (var s in sounds)
            {
                if (s == null || s.kind != kind || !HasClip(s)) continue;
                if (s.element == null) shared ??= s;
                else if (s.element == element) return s;
            }
            return shared;
        }

        private static bool HasClip(SfxClips s)
        {
            if (s.clips == null) return false;
            foreach (var c in s.clips)
                if (c != null) return true;
            return false;
        }

        private static AudioClip PickClip(SfxClips s)
        {
            int start = Pick.Next(s.clips.Length);
            for (int i = 0; i < s.clips.Length; i++)
            {
                var c = s.clips[(start + i) % s.clips.Length];
                if (c != null) return c;
            }
            return null;
        }
    }
}
