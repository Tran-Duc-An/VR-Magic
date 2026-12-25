using System;
using LHAN.Combat;
using UnityEngine;

namespace LHAN.Dungeon.Interactables
{
    public sealed class Npc : MonoBehaviour, IInteractable
    {
        [SerializeField] private string quip = "Coins in, goods out. No refunds.";
        [SerializeField] private string[] lines;
        private int lastLine = -1;
        private Animator animator;
        public LHAN.Combat.HeroDef Hero { get; set; }
        public string Quip => quip;
        public string Prompt => Hero != null ? string.Format(LHAN.UI.Strings.HeroPrompt, Hero.displayName) : quip;
        public bool CanInteract => true;
        public event Action<string> Spoke;

        public void Configure(string line) => quip = line ?? string.Empty;
        public void ConfigureLines(string[] quips)
        {
            lines = quips;
            if (quips != null && quips.Length > 0) quip = quips[0];
        }
        public void Talk()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator != null) animator.SetTrigger("Waving");
            if (lines != null && lines.Length == 0) lines = null;
            if (lines != null && lines.Length > 0)
            {
                int pick = UnityEngine.Random.Range(0, lines.Length);
                if (lines.Length > 1 && pick == lastLine) pick = (pick + 1) % lines.Length;
                lastLine = pick;
                quip = lines[pick];
            }
            LHAN.UI.SpeechBubble.Show(transform, quip);
            Spoke?.Invoke(quip);
        }
        public bool Interact() { Talk(); return true; }
        void IInteractable.Interact(Inventory inventory) => Talk();
    }
}
