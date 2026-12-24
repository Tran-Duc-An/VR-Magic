using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>The one big event of a fight area: a tide, a fire, an ambush, a falling wall.</summary>
    public abstract class BattleMoment : MonoBehaviour
    {
        /// <summary>A second line, shown at LateLineAt seconds.</summary>
        public string lateLine;
        /// <summary>The camera turns here for GlanceSeconds when the moment starts. No enemy is alive then.</summary>
        public Transform lookAt;
        public float glanceSeconds = 3f;
        private float startedAt = -1f;

        public bool Started => startedAt >= 0f;
        public float Elapsed => Started ? Time.time - startedAt : 0f;
        /// <summary>How long the next wave waits.</summary>
        public virtual float HoldSeconds => 6f;
        public virtual float LateLineAt => 4f;
        /// <summary>Slows everybody in the battle, not only in this area.</summary>
        public virtual float MoveMultiplier => 1f;

        public void Begin()
        {
            if (Started) return;
            startedAt = Time.time;
            OnBegin();
        }

        /// <summary>Jump to the end, for a retry from a later checkpoint.</summary>
        public void Settle()
        {
            startedAt = Time.time - 1000f;
            OnSettle();
        }

        protected virtual void OnBegin() { }
        protected virtual void OnSettle() { }
    }
}
