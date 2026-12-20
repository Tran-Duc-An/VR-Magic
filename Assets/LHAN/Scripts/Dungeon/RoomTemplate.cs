using UnityEngine;

namespace LHAN.Dungeon
{
    [CreateAssetMenu(menuName = "LHAN/Room Template")]
    public sealed class RoomTemplate : ScriptableObject
    {
        public string id;
        public RoomSize size;
        public string[] rows;
    }
}
