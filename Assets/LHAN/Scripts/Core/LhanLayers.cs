using UnityEngine;

namespace LHAN.Core
{
    /// <summary>Physics layers 20–27 reserved for LHAN (design doc §5.7).</summary>
    public static class LhanLayers
    {
        public const int PlayerIndex = 20;
        public const int EnemyIndex = 21;
        public const int PlayerProjectileIndex = 22;
        public const int EnemyProjectileIndex = 23;
        public const int WallIndex = 24;
        public const int CoverIndex = 25;
        public const int GroundIndex = 26;
        public const int PickupIndex = 27;

        public static readonly string[] Names =
        {
            "LHAN_Player", "LHAN_Enemy", "LHAN_PlayerProjectile", "LHAN_EnemyProjectile",
            "LHAN_Wall", "LHAN_Cover", "LHAN_Ground", "LHAN_Pickup"
        };

        public static int Player => LayerIndex("LHAN_Player", PlayerIndex);
        public static int Enemy => LayerIndex("LHAN_Enemy", EnemyIndex);
        public static int Wall => LayerIndex("LHAN_Wall", WallIndex);
        public static int Cover => LayerIndex("LHAN_Cover", CoverIndex);
        public static int Ground => LayerIndex("LHAN_Ground", GroundIndex);
        public static int Pickup => LayerIndex("LHAN_Pickup", PickupIndex);

        public static int LayerIndex(string layerName, int fallback)
        {
            int index = LayerMask.NameToLayer(layerName);
            return index >= 0 ? index : fallback;
        }

        public static void SetRecursive(GameObject target, int layer)
        {
            if (target == null) return;
            target.layer = layer;
            var children = target.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++) children[i].gameObject.layer = layer;
        }

        /// <summary>Applies the LHAN collision matrix (§5.7): projectiles hit walls, cover and the opposing team; pickups only hit the player.</summary>
        public static void ConfigureCollisionMatrix()
        {
            int[] lhan = { PlayerIndex, EnemyIndex, PlayerProjectileIndex, EnemyProjectileIndex, WallIndex, CoverIndex, GroundIndex, PickupIndex };
            for (int layer = 0; layer < 32; layer++)
            {
                for (int other = layer; other < 32; other++)
                {
                    bool aLhan = IsLhan(layer);
                    bool bLhan = IsLhan(other);
                    if (!aLhan && !bLhan) continue;
                    bool collide = !aLhan || !bLhan ? CollidesWithDefault(aLhan ? layer : other) : Collides(layer, other);
                    Physics.IgnoreLayerCollision(layer, other, !collide);
                }
            }
        }

        private static bool IsLhan(int layer) => layer >= PlayerIndex && layer <= PickupIndex;

        private static bool CollidesWithDefault(int lhanLayer)
            => lhanLayer == PlayerIndex || lhanLayer == EnemyIndex || lhanLayer == GroundIndex;

        private static bool Collides(int a, int b)
        {
            if (a > b) { int t = a; a = b; b = t; }
            if (a == GroundIndex) return b == PlayerIndex || b == EnemyIndex || b == GroundIndex;
            if (a == WallIndex || a == CoverIndex) return b == PlayerIndex || b == EnemyIndex || b == WallIndex ||
                b == CoverIndex || b == PlayerProjectileIndex || b == EnemyProjectileIndex;
            if (a == PickupIndex) return b == PlayerIndex;
            if (a == PlayerIndex) return b == EnemyIndex || b == WallIndex || b == CoverIndex || b == GroundIndex || b == PickupIndex;
            if (a == EnemyIndex) return b == EnemyIndex || b == WallIndex || b == CoverIndex || b == GroundIndex;
            if (a == PlayerProjectileIndex) return b == EnemyIndex || b == WallIndex || b == CoverIndex;
            if (a == EnemyProjectileIndex) return b == PlayerIndex || b == WallIndex || b == CoverIndex;
            return false;
        }
    }
}
