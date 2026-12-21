using UnityEngine;
using LHAN.Combat;

namespace LHAN.Dungeon
{
    [CreateAssetMenu(menuName = "LHAN/Floor Recipe")]
    public sealed class FloorRecipe : ScriptableObject
    {
        public int floorIndex;
        public string displayName;
        public int requiredCombat;
        public Vector2Int optionalCombat;
        public float championChance;
        public RoomType lootRoom;
        public RoomType exitRoom;
        public int[] waveBudgets;
        public EnemyDef[] enemyPool;
        public float enemyHpScale = 1f;
        public float[] floorMix = { 0.8f, 0.15f, 0.05f };
        public string bannerKey;
        public GameObject bannerPrefab;
        public Color fogColor = new Color(0.043f, 0.051f, 0.071f);
        public float fogDensity = 0.03f;
        public string exploreMusicKey;
        public string combatMusicKey;
        public int specialRooms = 1;
        public int wavesPerRoom;
        public RoomTemplate[] combatTemplates;
        public RoomTemplate[] smallTemplates;
        public RoomTemplate specialTemplate;
        public RoomTemplate bossTemplate;
        public RoomTemplate hubTemplate;
    }
}
