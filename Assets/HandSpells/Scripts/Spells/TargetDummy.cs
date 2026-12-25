using System.Collections;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Training dummy: shows hit feedback (flash, knockback spring, damage numbers),
    /// breaks apart at 0 HP and respawns.
    /// </summary>
    public class TargetDummy : MonoBehaviour, IDamageable, IAimTarget
    {
        [SerializeField] private Transform visual;
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float spring = 60f;
        [SerializeField] private float damping = 9f;
        [SerializeField] private float maxOffset = 1.5f;
        [Tooltip("Height of the aim/hit point above the visual's pivot.")]
        [SerializeField] private float centerHeight = 1f;
        [Tooltip("How far a hit slides the visual. 0 = fixed to its post, it only leans.")]
        [SerializeField] private float knockScale = 1f;
        [Tooltip("Degrees of lean per meter of knockback offset.")]
        [SerializeField] private float leanScale = 40f;

        private float health;
        private Vector3 offset, velocity, home;
        private Renderer[] renderers;
        private MaterialPropertyBlock mpb;
        private float flash;
        private Color flashColor = Color.white;
        private float scorch, frost;
        private TextMesh hpLabel;
        private bool broken;
        private readonly StatusSet statuses = new StatusSet();
        private TextMesh statusLabel;
        private float dotTick, dripTick;
        private readonly System.Text.StringBuilder sb = new System.Text.StringBuilder();

        public StatusSet Statuses => statuses;

        /// <summary>Live targets, for aim assist and homing.</summary>
        public static readonly System.Collections.Generic.List<TargetDummy> All = new System.Collections.Generic.List<TargetDummy>();
        public bool Alive => !broken && isActiveAndEnabled;

        private void OnEnable() { All.Add(this); AimTargets.All.Add(this); }
        private void OnDisable() { All.Remove(this); AimTargets.All.Remove(this); }
        /// <summary>Frozen, stunned or rooted: cannot be knocked around.</summary>
        private bool Held => statuses.Has(StatusKind.Freeze) || statuses.Has(StatusKind.Stun) || statuses.Has(StatusKind.Root);

        public Vector3 Center => visual != null ? visual.position + Vector3.up * centerHeight :transform.position + Vector3.up;

        private Quaternion homeRotation = Quaternion.identity;
        private bool emissionReady;

        private void Awake()
        {
            if (visual == null) visual = transform.childCount > 0 ? transform.GetChild(0) : transform;
            home = visual.localPosition;
            homeRotation = visual.localRotation;
            renderers = visual.GetComponentsInChildren<Renderer>();
            mpb = new MaterialPropertyBlock();
            health = maxHealth;

            var label = new GameObject("HP");
            label.transform.SetParent(transform, false);
            label.transform.localPosition = Vector3.up * 2.35f;
            hpLabel = label.AddComponent<TextMesh>();
            hpLabel.anchor = TextAnchor.MiddleCenter;
            hpLabel.characterSize = 0.05f;
            hpLabel.fontSize = 48;

            var sl = new GameObject("Status");
            sl.transform.SetParent(label.transform, false);
            sl.transform.localPosition = Vector3.up * 0.28f;
            statusLabel = sl.AddComponent<TextMesh>();
            statusLabel.anchor = TextAnchor.MiddleCenter;
            statusLabel.characterSize = 0.035f;
            statusLabel.fontSize = 48;
            statusLabel.richText = true;
            UpdateLabel();
        }

        public void TakeHit(in SpellHit hit)
        {
            if (broken) return;
            health -= hit.Amount;
            Push(hit.Push);
            flash = 1f;
            flashColor = hit.Element != null ? VfxKit.Ldr(hit.Element.glow) : Color.white;

            if (hit.Element != null && (ElementEnv.Of(hit.Element) & EnvFlags.Heat) != 0) AddScorch(hit.Amount);

            if (VfxArt.ShowDamageNumbers)
            {
                Color c = hit.Element != null ? VfxKit.Ldr(hit.Element.glow) : Color.white;
                FloatingText.Spawn(hit.Point + Vector3.up * 0.4f + Random.insideUnitSphere * 0.2f,
                    Mathf.RoundToInt(hit.Amount).ToString(), Color.Lerp(c, Color.white, 0.4f), 1f + hit.Amount / 60f);
            }

            if (health <= 0f) StartCoroutine(BreakAndRespawn(hit));
            UpdateLabel();
        }

        public void Push(Vector3 v)
        {
            if (Held) return;
            if (statuses.Has(StatusKind.Slow)) v *= 0.5f;
            velocity += v;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Vector3 acc = -spring * offset - damping * velocity;
            velocity += acc * dt;
            offset += velocity * dt;
            if (offset.magnitude > maxOffset) offset = offset.normalized * maxOffset;
            if (visual != null && !broken)
            {
                Vector3 o = offset;
                // Realistic targets face the player, so the world-space push must be turned into their space,
                // and they are too heavy to leave the ground.
                if (VfxArt.Realistic && visual.parent != null)
                {
                    o = visual.parent.InverseTransformDirection(offset);
                    o.y = 0f;
                }
                visual.localPosition = home + new Vector3(o.x, Mathf.Max(o.y, -0.2f), o.z) * knockScale;
                // lean away from the hit direction
                Vector3 lean = new Vector3(o.z, 0f, -o.x) * leanScale;
                visual.localRotation = Quaternion.Euler(lean) * homeRotation;
            }

            if (Held) velocity *= Mathf.Exp(-20f * dt);
            UpdateStatuses(dt);

            flash = Mathf.Max(0f, flash - dt * 4f);
            if (VfxArt.Realistic) UpdateSurface(dt);
            else
            {
                if (!emissionReady)
                {
                    // Only the glowing look needs the keyword; the realistic one leaves model materials untouched.
                    emissionReady = true;
                    foreach (var r in renderers)
                        foreach (var m in r.sharedMaterials)
                            if (m != null) m.EnableKeyword("_EMISSION");
                }
                Color glow = flashColor * (flash * 4f) + StatusTint() * (0.5f + 0.25f * Mathf.Sin(Time.time * 8f));
                foreach (var r in renderers)
                {
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_EmissionColor", glow);
                    r.SetPropertyBlock(mpb);
                }
            }

            bool labels = !VfxArt.Realistic;
            if (hpLabel != null && hpLabel.gameObject.activeSelf != labels) hpLabel.gameObject.SetActive(labels);
            if (statusLabel != null) statusLabel.text = StatusText();
            if (hpLabel != null && Camera.main != null)
                hpLabel.transform.rotation = Quaternion.LookRotation(hpLabel.transform.position - Camera.main.transform.position);
        }

        /// <summary>Realistic look: damage is written on the surface (char, frost), never as a glow.</summary>
        private void UpdateSurface(float dt)
        {
            frost = Mathf.MoveTowards(frost, statuses.Has(StatusKind.Freeze) ? 1f : 0f, dt * 2.5f);
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].HasProperty("_BaseColor")) continue;
                    Color full = mats[i].GetColor("_BaseColor");
                    Color c = Color.Lerp(full, full * 0.1f, scorch);
                    if (statuses.Has(StatusKind.Wet)) c = Color.Lerp(c, c * 0.55f, 0.8f); // soaked
                    c = Color.Lerp(c, new Color(0.62f, 0.76f, 0.9f), frost * 0.65f);
                    c.a = full.a;
                    r.GetPropertyBlock(mpb, i);
                    mpb.SetColor("_BaseColor", c);
                    mpb.SetColor("_EmissionColor", Color.black);
                    r.SetPropertyBlock(mpb, i);
                }
            }
        }

        private void AddScorch(float damage) => scorch = Mathf.Clamp01(scorch + damage / maxHealth * 1.2f);

        private void UpdateStatuses(float dt)
        {
            statuses.Prune();
            // Realistic: water keeps running off a soaked target.
            if (VfxArt.Realistic && !broken && statuses.Has(StatusKind.Wet) && (dripTick += dt) > 0.12f)
            {
                dripTick = 0f;
                Vector2 d = Random.insideUnitCircle.normalized * 0.22f;
                VfxArt.Drops(Center + new Vector3(d.x, Random.Range(-0.3f, 0.5f), d.y), Vector3.down, 1, new Vector2(0f, 0.3f),
                    new Vector2(0.018f, 0.032f), new Vector2(0.35f, 0.55f), 5f, 0.02f, 0.45f, 0.06f, 1f);
            }
            dotTick += dt;
            if (dotTick < 0.5f || broken) return;
            dotTick = 0f;
            foreach (var kv in statuses.All)
            {
                if (kv.Key != StatusKind.Burn && kv.Key != StatusKind.Shock) continue;
                float dmg = kv.Value.Magnitude * 0.5f;
                if (dmg <= 0f) continue;
                health -= dmg;
                if (kv.Key == StatusKind.Burn) AddScorch(dmg);
                if (kv.Key == StatusKind.Shock && VfxArt.Realistic) VfxArt.CrawlTarget(this, 0.2f, new Color(0.45f, 0.5f, 1f));
                if (VfxArt.ShowDamageNumbers)
                    FloatingText.Spawn(Center + Vector3.up * 0.2f + Random.insideUnitSphere * 0.25f,
                        Mathf.CeilToInt(dmg).ToString(), StatusSet.ColorOf(kv.Key), 0.6f);
                if (kv.Key == StatusKind.Burn && VfxArt.Realistic)
                    VfxKit.Burst(Center, Quaternion.identity, new BurstSpec
                    {
                        Count = 3, ColorA = new Color(1f, 0.8f, 0.55f), ColorB = new Color(1f, 0.5f, 0.25f),
                        Speed = new Vector2(0.1f, 0.5f), Size = new Vector2(0.18f, 0.35f), Life = new Vector2(0.4f, 0.8f),
                        Gravity = -0.3f, Radius = 0.3f, Material = VfxArt.FlameMat
                    });
                else if (kv.Key == StatusKind.Burn)
                    VfxKit.Burst(Center, Quaternion.identity, new BurstSpec
                    {
                        Count = 6, ColorA = new Color(1f, 0.6f, 0.2f), ColorB = new Color(1f, 0.25f, 0.05f),
                        Speed = new Vector2(0.3f, 1.2f), Size = new Vector2(0.05f, 0.12f), Life = new Vector2(0.3f, 0.6f),
                        Gravity = -0.3f, Radius = 0.35f, Material = VfxKit.Hot
                    });
            }
            UpdateLabel();
            if (health <= 0f && !broken) StartCoroutine(BreakAndRespawn(new SpellHit { Point = Center }));
        }

        private Color StatusTint()
        {
            Color c = Color.black;
            int n = 0;
            foreach (var kv in statuses.All)
                if (kv.Value.Until > Time.time) { c += StatusSet.ColorOf(kv.Key); n++; }
            return n > 0 ? c / n : Color.black;
        }

        private string StatusText()
        {
            sb.Clear();
            foreach (var kv in statuses.All)
            {
                if (kv.Value.Until <= Time.time) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(StatusSet.ColorOf(kv.Key))).Append('>')
                  .Append(kv.Key).Append("</color>");
            }
            return sb.ToString();
        }

        private IEnumerator BreakAndRespawn(SpellHit hit)
        {
            broken = true;
            statuses.Clear();
            var color = hit.Element != null ? hit.Element.glow : Color.white;
            if (VfxArt.Realistic) VfxArt.Fragments(Center, transform.position, name.Contains("Armor"));
            else
            {
                VfxKit.Burst(Center, Quaternion.identity, new BurstSpec
                {
                    Count = 60, ColorA = VfxKit.Ldr(color), ColorB = Color.white,
                    Speed = new Vector2(2f, 7f), Size = new Vector2(0.05f, 0.15f), Life = new Vector2(0.4f, 1f),
                    Gravity = 0.8f, Radius = 0.4f, Stretched = true, Drag = 1f, Material = VfxKit.Hot
                });
                VfxKit.Burst(Center, Quaternion.identity, new BurstSpec
                {
                    Count = 25, ColorA = new Color(0.35f, 0.3f, 0.25f, 0.8f), ColorB = new Color(0.2f, 0.18f, 0.15f, 0.8f),
                    Speed = new Vector2(1f, 5f), Size = new Vector2(0.08f, 0.2f), Life = new Vector2(0.8f, 1.4f),
                    Gravity = 1.5f, Radius = 0.4f, Material = VfxKit.Smoke
                });
            }
            if (visual != null) visual.gameObject.SetActive(false);
            ProceduralAudio.Play(SfxKind.Break, Center, 0.8f, 1.3f);

            yield return new WaitForSeconds(2f);

            health = maxHealth;
            scorch = frost = 0f;
            offset = velocity = Vector3.zero;
            if (visual != null)
            {
                visual.localPosition = home;
                visual.localRotation = homeRotation;
                visual.gameObject.SetActive(true);
            }
            broken = false;
            UpdateLabel();
        }

        private void UpdateLabel()
        {
            if (hpLabel != null) hpLabel.text = Mathf.Max(0, Mathf.CeilToInt(health)).ToString();
        }
    }
}
