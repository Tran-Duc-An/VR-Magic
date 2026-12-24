using UnityEngine;

namespace LHAN.Combat
{
    public sealed class StatusEffects : MonoBehaviour
    {
        private float burnUntil, nextBurnAt, chillUntil, freezeUntil, chillImmuneUntil, shockUntil;
        private float lastChillAt = -100f;
        private Team burnSource = Team.Player;
        private Health health;

        /// <summary>Water or mud underfoot. 1 is firm ground.</summary>
        public float TerrainMultiplier { get; set; } = 1f;

        public float SpeedMultiplier
        {
            get
            {
                if (Time.time < freezeUntil) return 0f;
                if (Time.time < chillUntil) return 0.6f * TerrainMultiplier;
                return TerrainMultiplier;
            }
        }
        public bool IsFrozen => Time.time < freezeUntil;
        public bool IsChilled => Time.time < chillUntil;

        private void Awake() => health = GetComponent<Health>();

        public void Apply(StatusKind kind) => Apply(kind, Team.Player);

        public void Apply(StatusKind kind, Team source)
        {
            switch (kind)
            {
                case StatusKind.Burn:
                    burnSource = source;
                    burnUntil = Time.time + 2f;
                    nextBurnAt = Time.time + 0.5f;
                    break;
                case StatusKind.Chill:
                    if (Time.time < chillImmuneUntil) break;
                    if (Time.time - lastChillAt <= 1.5f)
                    {
                        ApplyFreeze(1.2f);
                        chillImmuneUntil = Time.time + 3f;
                    }
                    else
                    {
                        chillUntil = Time.time + 1.5f;
                        lastChillAt = Time.time;
                    }
                    break;
                case StatusKind.Freeze:
                    ApplyFreeze(1.2f);
                    break;
                case StatusKind.Shock:
                    shockUntil = Time.time + 3f;
                    break;
            }
        }

        public bool Has(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.Burn: return Time.time < burnUntil;
                case StatusKind.Chill: return Time.time < chillUntil;
                case StatusKind.Freeze: return Time.time < freezeUntil;
                case StatusKind.Shock: return Time.time < shockUntil;
                default: return false;
            }
        }

        public int ConsumeShockBonus()
        {
            if (Time.time >= shockUntil) return 0;
            shockUntil = 0f;
            return 3;
        }

        private void Update()
        {
            if (health == null || !health.IsAlive) return;
            while (Time.time >= nextBurnAt && nextBurnAt <= burnUntil && burnUntil > 0f)
            {
                var dot = new DamageInfo(1, burnSource, DamageKind.Spell, transform.position,
                    Vector3.zero, 0f, null, false);
                health.ApplyDamage(dot);
                nextBurnAt += 0.5f;
            }
            if (Time.time >= burnUntil) burnUntil = 0f;
        }

        private void ApplyFreeze(float seconds)
        {
            freezeUntil = Time.time + seconds;
            chillUntil = 0f;
        }
    }
}
