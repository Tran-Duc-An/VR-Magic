using UnityEngine;

namespace LHAN.Player
{
    public static class HeroRig
    {
        /// <summary>Weapon sockets CharacterFactory adds to every human model: +Y along the blade, +Z along the edge.</summary>
        public const string RightSlot = "handslot.r", LeftSlot = "handslot.l";

        public static Transform Find(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = Find(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
