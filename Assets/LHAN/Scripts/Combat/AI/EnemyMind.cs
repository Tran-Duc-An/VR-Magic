using System;
using UnityEngine;

namespace LHAN.Combat
{
    public enum MindMode { Unaware, Search, Fight, BackOff }
    public enum MindAct { Stand, Move, Attack, Block, Evade }

    [Serializable]
    public struct EnemyTraits
    {
        public float sight, hearing;
        public float walkSpeed, runSpeed;
        public bool canBlock, elite, ranged;
        public float preferredMin, preferredMax;
        public float feintChance;
        public MeleeAttack[] attacks;

        public float Reach
        {
            get
            {
                float best = 0f;
                if (attacks != null) foreach (var a in attacks) best = Mathf.Max(best, a.reach);
                return best > 0f ? best : 1.5f;
            }
        }
    }

    public struct MindSenses
    {
        public float Now;
        public Vector3 Self, Forward, Player, PlayerForward;
        public bool LineOfSight, PlayerHidden;
        public float Health;            // 0..1
        public int Allies, StartingAllies; // including self
        public bool HasTurn;            // granted by the attack director
        public Vector3 Crowd;           // push away from close allies
    }

    public struct MindOrder
    {
        public MindAct Act;
        public Vector3 Destination;
        public float Speed;
        public bool FacePlayer;
        public bool WantsTurn, Urgent;
        public int Attack;
        public bool Feint;
    }

    /// <summary>
    /// The deciding half of an enemy (GDD §2.23), with no Unity scene behind it, so seeded tests can watch it think.
    /// Fair by construction: it only learns what it could see or hear, and only after its own reaction delay.
    /// </summary>
    public sealed class EnemyMind
    {
        public const float FieldOfView = 65f, CloseSense = 2.5f;
        public const float MinReaction = 0.25f, MaxReaction = 0.40f;
        public const float LoseSightSeconds = 0.6f;
        public const float BaseBlockChance = 0.35f, BlockPerRepeat = 0.15f, MaxBlockChance = 0.80f;
        public const float PunishChance = 0.75f;

        private readonly EnemyTraits traits;
        private readonly PlayerHabits habits;
        private readonly System.Random random;
        private float seenSince = -1f, lastSeenAt = -100f, noiseAt = -1f, swingAt = -1f, whiffAt = -1f;
        private float strafeUntil, attackReadyAt, backOffUntil, searchUntil, searchHintAt, urgentUntil, evadeUntil;
        private int strafe = 1, forcedAttack = -1;
        private bool aware, fledWounded, fledAlone, planned;
        private int plannedAttack;
        private bool plannedFeint;
        private Vector3 noisePosition, searchPoint;

        public EnemyMind(EnemyTraits traits, int seed, PlayerHabits habits)
        {
            this.traits = traits;
            this.habits = habits ?? new PlayerHabits();
            random = new System.Random(seed);
            Reaction = Range(MinReaction, MaxReaction);
            strafe = random.Next(2) == 0 ? -1 : 1;
        }

        public MindMode Mode { get; private set; } = MindMode.Unaware;
        /// <summary>Human delay between seeing something and acting on it.</summary>
        public float Reaction { get; }
        public Vector3 LastSeen { get; private set; }
        public bool SeesPlayer { get; private set; }

        // --- what it can notice --------------------------------------------------------------------------------------------
        public void HearNoise(Vector3 at, float loudness, Vector3 self, float now)
        {
            if (noiseAt >= 0f || Flat(at - self).magnitude > loudness * Mathf.Max(0.1f, traits.hearing)) return;
            noiseAt = now + Reaction;
            noisePosition = at;
        }

        /// <summary>The player raised a weapon in view. Decided only after the reaction delay.</summary>
        public void SeePlayerWindup(float now) { if (SeesPlayer && swingAt < 0f) swingAt = now + Reaction; }

        /// <summary>The player swung and hit nothing.</summary>
        public void SeePlayerMiss(float now) { if (SeesPlayer) whiffAt = now + Reaction; }

        public void NoteAttackFinished(float now, float extraPause = 0f)
        {
            attackReadyAt = now + Range(0.3f, 0.9f) + extraPause;
            planned = false;
        }

        /// <summary>After a feint the real blow follows at once, and it is a different one.</summary>
        public void NoteFeintFinished(int feinted, float now)
        {
            planned = false;
            attackReadyAt = now;
            forcedAttack = traits.attacks != null && traits.attacks.Length > 1 ? (feinted + 1 + random.Next(traits.attacks.Length - 1)) % traits.attacks.Length : -1;
        }

        // --- thinking -----------------------------------------------------------------------------------------------------
        public MindOrder Think(in MindSenses s)
        {
            Perceive(s);
            if (!aware) return Search(s);
            Vector3 toPlayer = Flat(s.Player - s.Self);
            float distance = toPlayer.magnitude;
            Vector3 toward = distance > 0.01f ? toPlayer / distance : Flat(s.Forward).normalized;

            if (WantsToBackOff(s)) return Away(s, toward);
            if (s.Now < evadeUntil) return Evade(s, toward);
            if (swingAt >= 0f && s.Now >= swingAt)
            {
                swingAt = -1f;
                bool threatened = distance <= 3.6f && Vector3.Angle(Flat(s.PlayerForward), -toward) <= 45f;
                if (threatened)
                {
                    float chance = Mathf.Min(MaxBlockChance, BaseBlockChance + BlockPerRepeat * Mathf.Max(0, habits.RepeatedSwings - 1));
                    if (traits.canBlock && Chance(chance)) return new MindOrder { Act = MindAct.Block, Destination = s.Self, FacePlayer = true };
                    if (!traits.canBlock && Chance(chance * 0.6f)) { evadeUntil = s.Now + 0.45f; return Evade(s, toward); }
                }
            }
            if (whiffAt >= 0f && s.Now >= whiffAt)
            {
                whiffAt = -1f;
                if (!traits.ranged && distance <= traits.Reach + 1.2f && Chance(PunishChance))
                {
                    urgentUntil = s.Now + 0.8f;
                    plannedAttack = Quickest();
                    plannedFeint = false;
                    planned = true;
                }
            }
            return traits.ranged ? FightRanged(s, toward, distance) : FightMelee(s, toward, distance);
        }

        private void Perceive(in MindSenses s)
        {
            Vector3 delta = Flat(s.Player - s.Self);
            float distance = delta.magnitude;
            bool visible = !s.PlayerHidden && s.LineOfSight && distance <= traits.sight &&
                (distance <= CloseSense || Vector3.Angle(Flat(s.Forward), delta) <= FieldOfView || aware && Mode != MindMode.Search);
            if (visible)
            {
                if (seenSince < 0f) seenSince = s.Now;
                if (s.Now - seenSince >= Reaction)
                {
                    if (!aware) attackReadyAt = Mathf.Max(attackReadyAt, s.Now + Range(0.3f, 0.9f));
                    aware = true;
                    if (Mode != MindMode.BackOff) Mode = MindMode.Fight;
                    LastSeen = s.Player;
                    lastSeenAt = s.Now;
                }
            }
            else
            {
                seenSince = -1f;
                if (aware && (s.PlayerHidden || s.Now - lastSeenAt > LoseSightSeconds)) BeginSearch(LastSeen, s.Now);
            }
            SeesPlayer = visible && aware;
            if (noiseAt >= 0f && s.Now >= noiseAt)
            {
                noiseAt = -1f;
                if (!aware) BeginSearch(noisePosition, s.Now);
            }
        }

        private void BeginSearch(Vector3 at, float now)
        {
            aware = false;
            Mode = MindMode.Search;
            searchPoint = LastSeen = at;
            searchUntil = now + 6f;
            searchHintAt = now + 7f;
        }

        private MindOrder Search(in MindSenses s)
        {
            if (Mode != MindMode.Search)
            {
                // Freshly arrived and unaware: look around, then start looking for the intruder.
                if (searchHintAt <= 0f) searchHintAt = s.Now + Range(1.5f, 3f);
                if (s.Now < searchHintAt) return new MindOrder { Act = MindAct.Stand, Destination = s.Self };
                BeginSearch(s.PlayerHidden ? s.Self : s.Player + Around(4f), s.Now);
            }
            if (Flat(searchPoint - s.Self).magnitude < 0.8f || s.Now > searchUntil)
            {
                // The room is locked: with nothing found, shouts slowly narrow it down, so a fight never stalls.
                bool hint = s.Now >= searchHintAt && !s.PlayerHidden;
                if (hint) searchHintAt = s.Now + 5f;
                searchPoint = (hint ? s.Player : LastSeen) + Around(hint ? 2.5f : 4f);
                searchUntil = s.Now + 3f;
            }
            return new MindOrder { Act = MindAct.Move, Destination = searchPoint + s.Crowd, Speed = traits.walkSpeed * 1.2f };
        }

        private bool WantsToBackOff(in MindSenses s)
        {
            if (Mode == MindMode.BackOff)
            {
                if (s.Now < backOffUntil) return true;
                Mode = MindMode.Fight;
                return false;
            }
            if (traits.elite) return false;
            bool wounded = !fledWounded && s.Health < 0.35f;
            bool alone = !fledAlone && s.StartingAllies >= 3 && s.Allies <= 1;
            if (!wounded && !alone) return false;
            fledWounded |= wounded;
            fledAlone |= alone;
            backOffUntil = s.Now + Range(1.8f, 3f);
            planned = false;
            Mode = MindMode.BackOff;
            return true;
        }

        private MindOrder Away(in MindSenses s, Vector3 toward) => new MindOrder
        {
            Act = MindAct.Move, Destination = s.Self - toward * 3f + Side(toward) * strafe + s.Crowd, Speed = traits.walkSpeed * 1.35f, FacePlayer = true
        };

        private MindOrder Evade(in MindSenses s, Vector3 toward) => new MindOrder
        {
            Act = MindAct.Evade, Destination = s.Self - toward * 2.5f, Speed = traits.runSpeed, FacePlayer = true
        };

        private MindOrder FightMelee(in MindSenses s, Vector3 toward, float distance)
        {
            bool urgent = s.Now < urgentUntil;
            if (!planned) { Plan(); }
            var attack = traits.attacks[plannedAttack];
            float strikeAt = Mathf.Max(0.9f, (attack.reach + attack.lunge) * 0.9f);
            bool wants = distance <= traits.Reach + 4f && (urgent || s.Now >= attackReadyAt);
            if (s.HasTurn && wants)
            {
                if (distance <= strikeAt)
                    return new MindOrder { Act = MindAct.Attack, Destination = s.Self, FacePlayer = true, WantsTurn = true, Attack = plannedAttack, Feint = plannedFeint && !urgent };
                return new MindOrder { Act = MindAct.Move, Destination = s.Player - toward * (strikeAt * 0.85f), Speed = distance > strikeAt + 1.5f || urgent ? traits.runSpeed : traits.walkSpeed * 1.25f, FacePlayer = true, WantsTurn = true };
            }
            // No turn yet: hold weapon distance and circle, which also carries the group around the flanks.
            float ring = traits.Reach + 1.3f;
            if (distance > ring + 3f)
                return new MindOrder { Act = MindAct.Move, Destination = s.Player - toward * ring + s.Crowd, Speed = traits.runSpeed, WantsTurn = wants, Urgent = urgent };
            if (s.Now >= strafeUntil)
            {
                strafeUntil = s.Now + Range(1.6f, 3.6f);
                if (Chance(0.45f)) strafe = -strafe;
            }
            Vector3 spot = s.Player - toward * ring + Side(toward) * (strafe * 1.6f) + s.Crowd * 1.5f;
            return new MindOrder { Act = MindAct.Move, Destination = spot, Speed = traits.walkSpeed, FacePlayer = true, WantsTurn = wants, Urgent = urgent };
        }

        private MindOrder FightRanged(in MindSenses s, Vector3 toward, float distance)
        {
            bool inBand = distance >= traits.preferredMin * 0.8f && distance <= traits.preferredMax * 1.15f;
            bool wants = inBand && s.Now >= attackReadyAt;
            if (wants && s.HasTurn) return new MindOrder { Act = MindAct.Attack, Destination = s.Self, FacePlayer = true, WantsTurn = true };
            if (s.Now >= strafeUntil) { strafeUntil = s.Now + Range(1.5f, 3f); if (Chance(0.5f)) strafe = -strafe; }
            float target = Mathf.Clamp(distance, traits.preferredMin, traits.preferredMax);
            return new MindOrder
            {
                Act = MindAct.Move, Destination = s.Player - toward * target + Side(toward) * (strafe * 1.5f) + s.Crowd,
                Speed = distance < traits.preferredMin * 0.7f ? traits.runSpeed : traits.walkSpeed, FacePlayer = distance < traits.preferredMax * 1.3f, WantsTurn = wants
            };
        }

        private void Plan()
        {
            planned = true;
            plannedAttack = forcedAttack >= 0 ? forcedAttack : ChooseAttack();
            plannedFeint = forcedAttack < 0 && traits.attacks.Length > 1 &&
                Chance(traits.feintChance * (1f + 1.5f * (habits.Share(PlayerAnswer.Block) + habits.Share(PlayerAnswer.SideStep))));
            forcedAttack = -1;
        }

        /// <summary>Weighted by the enemy's own taste times what works against this player.</summary>
        public int ChooseAttack()
        {
            float total = 0f;
            foreach (var a in traits.attacks) total += Mathf.Max(0.01f, a.weight) * habits.Appeal(a.type, a.heavy);
            double roll = random.NextDouble() * total;
            for (int i = 0; i < traits.attacks.Length; i++)
            {
                roll -= Mathf.Max(0.01f, traits.attacks[i].weight) * habits.Appeal(traits.attacks[i].type, traits.attacks[i].heavy);
                if (roll <= 0.0) return i;
            }
            return traits.attacks.Length - 1;
        }

        private int Quickest()
        {
            int best = 0;
            for (int i = 1; i < traits.attacks.Length; i++) if (traits.attacks[i].windup < traits.attacks[best].windup) best = i;
            return best;
        }

        private bool Chance(float p) => random.NextDouble() < p;
        private float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
        private Vector3 Around(float radius)
        {
            float angle = Range(0f, Mathf.PI * 2f);
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Range(radius * 0.4f, radius);
        }
        private static Vector3 Side(Vector3 toward) => new Vector3(toward.z, 0f, -toward.x);
        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
