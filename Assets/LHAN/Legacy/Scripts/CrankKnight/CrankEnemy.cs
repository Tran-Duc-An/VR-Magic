using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Dungeon enemy that spells can hurt (IDamageable) and aim assist can lock onto (IAimTarget).
    /// Three kinds: Melee (chases and hits), Caster (keeps distance and shoots), Boss (slam + burst).
    /// Stays in its room until the player enters, then fights until it dies.
    /// </summary>
    public class CrankEnemy : MonoBehaviour, IDamageable, IAimTarget
    {
        public enum Kind { Melee, Caster, Boss }

        private Kind kind;
        private int roomIndex;
        private CrankKnightPlayer player;
        private CrankKnightGame game;
        private Transform visual;
        private Renderer[] renderers;
        private MaterialPropertyBlock mpb;
        private Transform hpRoot, hpFill;
        private float hpBarWidth = 1.1f;
        private float maxHealth, health, moveSpeed, damage, cooldown, dotTick, flash, centerHeight, radius;
        private float attackCooldown = 1.25f;
        private Vector3 knock;
        private bool dead, active, busy;
        private Color flashColor = Color.white;
        private readonly StatusSet statuses = new StatusSet();

        public bool Alive => !dead && active;
        public bool Fighting => active && !dead;
        public Vector3 Center => transform.position + Vector3.up * centerHeight;
        public StatusSet Statuses => statuses;
        public Kind EnemyKind => kind;
        public int RoomIndex => roomIndex;
        public float HealthFraction => maxHealth > 0f ? Mathf.Clamp01(health / maxHealth) : 0f;
        /// <summary>Invoked when the enemy dies (including status damage).</summary>
        public event Action<CrankEnemy> Died;

        private void OnEnable()
        {
            if (!AimTargets.All.Contains(this)) AimTargets.All.Add(this);
        }

        private void OnDisable()
        {
            AimTargets.All.Remove(this);
        }

        public void Setup(Kind enemyKind, int room, CrankKnightPlayer target, CrankKnightGame owner, Transform visualRoot,
            float hp, float speed, float hitDamage, float size)
        {
            kind = enemyKind;
            roomIndex = room;
            player = target;
            game = owner;
            visual = visualRoot;
            maxHealth = health = hp;
            moveSpeed = speed;
            damage = hitDamage;
            centerHeight = 1.05f * size;
            radius = 0.45f * size;
            attackCooldown = kind == Kind.Boss ? 2.6f : (kind == Kind.Caster ? 2.5f : 1.35f);
            cooldown = kind == Kind.Boss ? 1.5f : UnityEngine.Random.Range(0.4f, 1.4f);
            renderers = visual != null ? visual.GetComponentsInChildren<Renderer>() : new Renderer[0];
            mpb = new MaterialPropertyBlock();
            hpBarWidth = kind == Kind.Boss ? 2.0f : 1.05f;
            BuildHealthBar(owner);
        }

        public void Activate()
        {
            active = true;
            cooldown = UnityEngine.Random.Range(0.5f, 1.2f);
        }

        private void BuildHealthBar(CrankKnightGame owner)
        {
            var root = new GameObject("HP").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, centerHeight * 2f + 0.35f, 0f);
            hpRoot = root;

            var back = CrankKnightPlayer.AddPart(root, PrimitiveType.Quad, "Back", Vector3.zero,
                new Vector3(hpBarWidth + 0.08f, 0.14f, 1f), owner != null ? owner.healthBackMat : null);
            back.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            hpFill = CrankKnightPlayer.AddPart(root, PrimitiveType.Quad, "Fill", new Vector3(0f, 0f, -0.01f),
                new Vector3(hpBarWidth, 0.09f, 1f), owner != null ? owner.healthMat : null);
            hpFill.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        public void TakeHit(in SpellHit hit)
        {
            if (dead) return;
            float amount = hit.Amount * (kind == Kind.Boss ? 0.8f : 1f);
            health -= amount;
            Push(hit.Push * (kind == Kind.Boss ? 0.3f : 1f));
            flash = 1f;
            flashColor = hit.Element != null ? VfxKit.Ldr(hit.Element.glow) : Color.white;
            Color c = hit.Element != null ? VfxKit.Ldr(hit.Element.glow) : Color.white;
            FloatingText.Spawn(Center + Vector3.up * 0.4f + UnityEngine.Random.insideUnitSphere * 0.25f,
                Mathf.Max(1, Mathf.RoundToInt(amount)).ToString(), Color.Lerp(c, Color.white, 0.35f),
                1f + amount / 70f);
            if (health <= 0f) Die(hit.Element);
        }

        public void Push(Vector3 velocity)
        {
            if (Held) return;
            if (statuses.Has(StatusKind.Slow)) velocity *= 0.5f;
            knock += velocity;
        }

        private bool Held => statuses.Has(StatusKind.Freeze) || statuses.Has(StatusKind.Stun) || statuses.Has(StatusKind.Root);

        private void Update()
        {
            if (!active || dead) return;
            float dt = Time.deltaTime;
            UpdateStatuses(dt);
            if (dead) return;

            flash = Mathf.Max(0f, flash - dt * 4f);
            UpdateEmission();
            UpdateHealthBar();

            if (knock.sqrMagnitude > 0.01f)
            {
                transform.position += Vector3.ClampMagnitude(knock, 12f) * dt;
                knock = Vector3.Lerp(knock, Vector3.zero, 1f - Mathf.Exp(-8f * dt));
            }

            if (player == null && game != null) player = game.Player;
            if (player == null || !player.Alive) { ClampToRoom(); return; }
            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            Vector3 dir = dist > 0.001f ? to / dist : transform.forward;
            float slow = statuses.Has(StatusKind.Slow) ? 0.5f : 1f;

            if (!Held)
            {
                cooldown -= dt;
                switch (kind)
                {
                    case Kind.Melee: UpdateMelee(dir, dist, slow, dt); break;
                    case Kind.Caster: UpdateCaster(dir, dist, slow, dt); break;
                    default: UpdateBoss(dir, dist, slow, dt); break;
                }
            }

            if (dir.sqrMagnitude > 0.001f && visual != null)
                visual.rotation = Quaternion.Slerp(visual.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-7f * dt));
            ClampToRoom();
        }

        private void UpdateMelee(Vector3 dir, float dist, float slow, float dt)
        {
            if (dist > 1.75f)
            {
                transform.position += dir * (moveSpeed * slow * dt);
            }
            else if (cooldown <= 0f)
            {
                cooldown = attackCooldown;
                flash = 1f;
                flashColor = new Color(1f, 0.3f, 0.2f);
                if (dist < 2.35f) player.TakeDamage(damage, transform.position);
            }
        }

        private void UpdateCaster(Vector3 dir, float dist, float slow, float dt)
        {
            if (dist < 6f) transform.position -= dir * (moveSpeed * slow * dt);
            else if (dist > 11f) transform.position += dir * (moveSpeed * slow * dt);
            if (cooldown <= 0f && dist < 26f)
            {
                cooldown = attackCooldown;
                Vector3 from = Center + dir * 0.6f;
                FireProjectile(from, player.Center, 7.5f);
                flash = 0.7f;
                flashColor = new Color(0.8f, 0.4f, 1f);
            }
        }

        private void UpdateBoss(Vector3 dir, float dist, float slow, float dt)
        {
            if (dist > 3.4f) transform.position += dir * (moveSpeed * slow * dt);
            if (busy || cooldown > 0f) return;
            if (dist < 4.8f)
            {
                cooldown = 3.1f;
                StartCoroutine(SlamRoutine());
            }
            else
            {
                cooldown = 4.4f;
                StartCoroutine(BurstRoutine());
            }
        }

        private IEnumerator SlamRoutine()
        {
            busy = true;
            flash = 1f;
            flashColor = new Color(1f, 0.25f, 0.15f);
            float t = 0f;
            while (t < 0.65f)
            {
                t += Time.deltaTime;
                if (visual != null) visual.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(t * 26f));
                yield return null;
            }
            if (visual != null) visual.localScale = Vector3.one;
            Vector3 c = transform.position;
            VfxKit.Burst(c, Quaternion.identity, new BurstSpec
            {
                Count = 40, ColorA = new Color(1f, 0.45f, 0.2f), ColorB = new Color(1f, 0.15f, 0.05f),
                Speed = new Vector2(3f, 9f), Size = new Vector2(0.04f, 0.12f), Life = new Vector2(0.25f, 0.6f),
                Gravity = 0.8f, Radius = 0.5f, Stretched = true, Drag = 1.5f, Material = VfxKit.Hot
            });
            FadingQuad.Spawn(c + Vector3.up * 0.1f, Vector3.up, VfxKit.RingMat, new Color(1f, 0.4f, 0.2f), 0.5f, 10f, 0.35f);
            ProceduralAudio.Play(SfxKind.Rumble, c, 0.9f, 0.8f);
            if (player != null && player.Alive && Vector3.Distance(player.transform.position, c) < 5.2f)
                player.TakeDamage(damage, c);
            busy = false;
        }

        private IEnumerator BurstRoutine()
        {
            busy = true;
            flash = 0.8f;
            flashColor = new Color(1f, 0.3f, 0.7f);
            yield return new WaitForSeconds(0.5f);
            if (dead || !active) { busy = false; yield break; }
            int count = 9;
            for (int i = 0; i < count; i++)
            {
                float ang = i * Mathf.PI * 2f / count;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                FireProjectile(Center + dir * 0.7f, Center + dir * 2f, 7f);
            }
            if (player != null)
                FireProjectile(Center + (player.Center - Center).normalized * 0.8f, player.Center, 9f);
            ProceduralAudio.Play(SfxKind.Whoosh, Center, 0.7f, 0.8f);
            busy = false;
        }

        private void FireProjectile(Vector3 from, Vector3 toward, float speed)
        {
            Vector3 dir = toward - from;
            if (dir.sqrMagnitude < 1e-4f) dir = transform.forward;
            CrankEnemyProjectile.Spawn(from, dir.normalized, speed, damage, player,
                game != null ? game.projectileMat : null, kind == Kind.Boss ? 0.42f : 0.3f);
        }

        private void UpdateStatuses(float dt)
        {
            statuses.Prune();
            dotTick += dt;
            if (dotTick < 0.5f) return;
            dotTick = 0f;
            foreach (var kv in statuses.All)
            {
                if (kv.Key != StatusKind.Burn && kv.Key != StatusKind.Shock) continue;
                float dmg = kv.Value.Magnitude * 0.5f;
                if (dmg <= 0f) continue;
                health -= dmg;
                FloatingText.Spawn(Center + Vector3.up * 0.2f + UnityEngine.Random.insideUnitSphere * 0.25f,
                    Mathf.CeilToInt(dmg).ToString(), StatusSet.ColorOf(kv.Key), 0.6f);
            }
            if (health <= 0f)
            {
                ElementDef src = null;
                foreach (var kv in statuses.All) { if (kv.Value.Source != null) { src = kv.Value.Source; break; } }
                Die(src);
            }
        }

        private void UpdateEmission()
        {
            if (renderers == null || renderers.Length == 0) return;
            Color glow = flashColor * (flash * 4f);
            Color tint = Color.black;
            foreach (var kv in statuses.All)
            {
                if (kv.Value.Until <= Time.time) continue;
                tint += StatusSet.ColorOf(kv.Key) * 0.45f;
            }
            glow += tint * (0.6f + 0.3f * Mathf.Sin(Time.time * 8f));
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", glow);
                r.SetPropertyBlock(mpb);
            }
        }

        private void UpdateHealthBar()
        {
            if (hpRoot == null) return;
            var cam = Camera.main;
            if (cam != null) hpRoot.rotation = Quaternion.LookRotation(hpRoot.position - cam.transform.position, Vector3.up);
            float f = HealthFraction;
            if (hpFill != null)
            {
                hpFill.localScale = new Vector3(hpBarWidth * f, 0.09f, 1f);
                hpFill.localPosition = new Vector3(-hpBarWidth * 0.5f + hpBarWidth * f * 0.5f, 0f, -0.01f);
            }
        }

        private void ClampToRoom()
        {
            if (game == null) return;
            if (!game.GetRoomBounds(roomIndex, out Vector3 min, out Vector3 max)) return;
            Vector3 p = transform.position;
            p.x = Mathf.Clamp(p.x, min.x + radius, max.x - radius);
            p.z = Mathf.Clamp(p.z, min.z + radius, max.z - radius);
            p.y = 0f;
            transform.position = p;
        }

        /// <summary>Debug / external kill (bypasses hit damage).</summary>
        public void Kill() => Die(null);

        private void Die(ElementDef element)
        {
            if (dead) return;
            dead = true;
            active = false;
            if (hpRoot != null) hpRoot.gameObject.SetActive(false);
            Color c = element != null ? element.glow : new Color(1f, 0.6f, 0.4f);
            VfxKit.Burst(Center, Quaternion.identity, new BurstSpec
            {
                Count = kind == Kind.Boss ? 140 : 44, ColorA = VfxKit.Ldr(c), ColorB = Color.white,
                Speed = new Vector2(2f, 7.5f), Size = new Vector2(0.05f, 0.16f), Life = new Vector2(0.4f, 1.0f),
                Gravity = 0.8f, Radius = 0.4f, Stretched = true, Drag = 1f, Material = VfxKit.Hot
            });
            ProceduralAudio.Play(SfxKind.Thump, Center, 0.85f, kind == Kind.Boss ? 0.45f : 1.2f);
            if (game != null) game.EnemyDied(this);
            Died?.Invoke(this);
            Destroy(gameObject);
        }
    }
}
