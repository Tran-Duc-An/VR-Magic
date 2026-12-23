using System.Collections.Generic;
using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>
    /// What the garrison has learned about the player in this run: how attacks get answered, and which swing keeps coming.
    /// Only things an onlooker could see go in here.
    /// </summary>
    public sealed class PlayerHabits
    {
        public const int Memory = 8;
        public static readonly PlayerHabits Current = new PlayerHabits();
        private readonly Queue<PlayerAnswer> answers = new Queue<PlayerAnswer>();
        private AttackType lastSwing;
        /// <summary>How many times in a row the player has used the same swing.</summary>
        public int RepeatedSwings { get; private set; }

        public void Reset()
        {
            answers.Clear();
            RepeatedSwings = 0;
        }

        public void NoteAnswer(PlayerAnswer answer)
        {
            answers.Enqueue(answer);
            while (answers.Count > Memory) answers.Dequeue();
        }

        public void NoteSwing(AttackType type)
        {
            RepeatedSwings = RepeatedSwings > 0 && type == lastSwing ? RepeatedSwings + 1 : 1;
            lastSwing = type;
        }

        /// <summary>Share of recent answers, 0 until at least two were seen.</summary>
        public float Share(PlayerAnswer answer)
        {
            if (answers.Count < 2) return 0f;
            int n = 0;
            foreach (var a in answers) if (a == answer) n++;
            return n / (float)Memory;
        }

        /// <summary>How attractive a type is against what this player usually does (1 = neutral).</summary>
        public float Appeal(AttackType type, bool heavy)
        {
            float duck = Share(PlayerAnswer.Duck), jump = Share(PlayerAnswer.Jump), side = Share(PlayerAnswer.SideStep),
                back = Share(PlayerAnswer.StepBack), block = Share(PlayerAnswer.Block);
            float score;
            switch (type)
            {
                case AttackType.Slash: score = 1f - 0.9f * duck + 1.6f * side - 0.5f * back + 0.6f * jump; break;
                case AttackType.Overhead: score = 1f + 1.6f * duck - 0.9f * side - 0.5f * back + 1.2f * jump; break;
                case AttackType.Thrust: score = 1f + 0.8f * duck - 0.9f * side + 1.8f * back + 0.4f * jump; break;
                default: score = 1f + 1.0f * duck + 1.2f * side - 0.5f * back - 0.9f * jump; break;
            }
            if (heavy) score += 1.4f * block;
            return Mathf.Max(0.08f, score);
        }
    }

    /// <summary>GDD §2.23: at most two enemies attack at the same time; the others hold their ground or flank.</summary>
    public sealed class AttackDirector
    {
        public const int MaxAttackers = 2;
        public const float RestSeconds = 1.2f;
        public static readonly AttackDirector Current = new AttackDirector();
        private readonly List<int> holders = new List<int>(MaxAttackers);
        private readonly Dictionary<int, float> restUntil = new Dictionary<int, float>();

        public int Attacking => holders.Count;
        public bool Holds(int id) => holders.Contains(id);

        /// <summary>Urgent requests (punishing a miss) skip the rest time but never the limit.</summary>
        public bool Request(int id, float now, bool urgent = false)
        {
            if (holders.Contains(id)) return true;
            if (holders.Count >= MaxAttackers) return false;
            if (!urgent && restUntil.TryGetValue(id, out float until) && now < until) return false;
            holders.Add(id);
            return true;
        }

        public void Release(int id, float now)
        {
            if (holders.Remove(id)) restUntil[id] = now + RestSeconds;
        }

        public void Clear()
        {
            holders.Clear();
            restUntil.Clear();
        }
    }
}
