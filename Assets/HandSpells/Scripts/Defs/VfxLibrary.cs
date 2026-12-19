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
    }
}
