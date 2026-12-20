using System;
using UnityEngine;

namespace LHAN.Dungeon.Interactables
{
    public sealed class Npc : MonoBehaviour
    {
        [SerializeField] private string quip = "Bones in, goods out. No refunds.";
        public string Quip => quip;
        public event Action<string> Spoke;

        public void Configure(string line) => quip = line ?? string.Empty;
        public void Talk() => Spoke?.Invoke(quip);
        public bool Interact() { Talk(); return true; }
    }
}
