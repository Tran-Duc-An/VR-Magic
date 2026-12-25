using System;
using UnityEngine;

namespace LHAN.Dungeon
{
    /// <summary>One model of the kit, with how it sits on its spot.</summary>
    [Serializable]
    public struct KitPiece
    {
        public Mesh mesh;
        public Material material;
        public Vector3 offset, scale;
        public float yaw;

        public Matrix4x4 Matrix => Matrix4x4.TRS(offset, Quaternion.Euler(0f, yaw, 0f), scale);
    }

    [Serializable]
    public sealed class KitSet
    {
        public string id;
        public KitPiece[] pieces = new KitPiece[0];
    }

    /// <summary>The models that rooms, corridors and the wood outside are built from (GDD §4.2). Made by WorldKitFactory.</summary>
    public sealed class DungeonKit : ScriptableObject
    {
        public const string ResourcePath = "LHAN/DungeonKit";

        public KitSet[] sets = new KitSet[0];
        public Material grass;
        /// <summary>A walled gate with a closed door. Its origin is the spot the player stands on; the gate is ahead along +Z.</summary>
        public GameObject exitGate;

        private static DungeonKit cached;
        public static DungeonKit Load() => cached != null ? cached : cached = Resources.Load<DungeonKit>(ResourcePath);

        public bool Pick(string id, System.Random random, out KitPiece piece)
        {
            piece = default;
            var set = Array.Find(sets, s => s.id == id);
            if (set == null || set.pieces.Length == 0) return false;
            piece = set.pieces[random.Next(set.pieces.Length)];
            return piece.mesh != null;
        }

        /// <summary>A loose copy with no collider, for dressing a place.</summary>
        public GameObject Place(string id, Transform parent, Vector3 position, float yaw, System.Random random, float size = 1f)
        {
            if (!Pick(id, random, out KitPiece piece)) return null;
            var go = new GameObject(id);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * size;
            Fill(go.transform, piece);
            return go;
        }

        public static GameObject Fill(Transform parent, in KitPiece piece)
        {
            var visual = new GameObject("Visual", typeof(MeshFilter), typeof(MeshRenderer));
            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = piece.offset;
            visual.transform.localRotation = Quaternion.Euler(0f, piece.yaw, 0f);
            visual.transform.localScale = piece.scale;
            visual.GetComponent<MeshFilter>().sharedMesh = piece.mesh;
            visual.GetComponent<MeshRenderer>().sharedMaterial = piece.material;
            return visual;
        }
    }
}
