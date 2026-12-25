using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Optional authored art for spells. Everything here has a procedural fallback in
    /// <see cref="VfxArt"/>, so the module still runs with an empty library.
    /// </summary>
    [CreateAssetMenu(menuName = "Hand Spells/VFX Library", fileName = "VfxLibrary")]
    public class VfxLibrary : ScriptableObject
    {
        [Tooltip("Scanned rock meshes for earth walls, pillars and thrown boulders.")]
        public Mesh[] rockMeshes = new Mesh[0];
        [Tooltip("Material for those rocks (and procedural rubble).")]
        public Material rockMaterial;
        [Tooltip("Leaf color for leaves blown off foliage.")]
        public Color leafColor = new Color(0.32f, 0.4f, 0.18f);

        [Header("Realistic flipbooks (optional; procedural sheets are used when empty)")]
        [Tooltip("Looping flame body, natural colors, straight alpha.")]
        public Texture2D fireFlipbook;
        [Tooltip("One-shot smoke puff, grey, alpha = density.")]
        public Texture2D smokeFlipbook;
        [Tooltip("One-shot fireball burst.")]
        public Texture2D explosionFlipbook;
        [Tooltip("Frames per side of the flipbook sheets above (8 = 8x8 = 64 frames).")]
        public int flipbookGrid = 8;

        [Header("Realistic look (off = the stylized look)")]
        [Tooltip("Lit smoke, small bright cores, embers, dust rings, scorching; no glowing rings or dummy flashes.")]
        public bool realistic;
        [Tooltip("Screen distortion above fire (HandSpells/HeatHaze). Needs the URP opaque texture. Empty = no haze.")]
        public Material heatHazeMaterial;
        [Tooltip("Floating damage numbers and reaction names.")]
        public bool showDamageNumbers = true;

        [Header("Recorded sounds (optional; procedural sounds are used when empty)")]
        public SfxClips[] sounds = new SfxClips[0];
    }

    /// <summary>Recorded clips that replace one procedural sound, for one element or for all.</summary>
    [System.Serializable]
    public class SfxClips
    {
        public SfxKind kind;
        [Tooltip("Only for spells of this element. Empty = every element without its own entry.")]
        public ElementDef element;
        [Tooltip("On: play all clips together as layers. Off: pick one at random.")]
        public bool layered;
        [Range(0f, 2f)] public float volume = 1f;
        public AudioClip[] clips = new AudioClip[0];
    }
}
