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
    }
}
