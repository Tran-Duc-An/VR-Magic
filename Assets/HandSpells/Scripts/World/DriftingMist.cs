using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// A few large, faint banks of ground mist drifting slowly, using the shared smoke material so
    /// spell light catches them. Kept sparse: big transparent quads are expensive per eye in VR.
    /// </summary>
    public class DriftingMist : MonoBehaviour
    {
        [SerializeField] private Vector3 area = new Vector3(24f, 0.3f, 22f);
        [SerializeField] private int count = 28;
        [SerializeField] private Vector2 size = new Vector2(3f, 5.5f);
        [SerializeField] private Color color = new Color(0.55f, 0.62f, 0.75f, 0.17f);
        [Tooltip("Keep the box well away from the player so mist never sweeps across the eyes.")]
        [SerializeField] private Vector3 wind = new Vector3(0.12f, 0f, 0.03f);

        private static readonly System.Collections.Generic.List<DriftingMist> Banks = new System.Collections.Generic.List<DriftingMist>();
        private static ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[128];
        private ParticleSystem mist;
        private float stirred;

        /// <summary>A gust shoves the mist banks away and round; they slow back to the breeze on their own.</summary>
        public static void Disturb(Vector3 center, float radius, float strength, float swirl)
        {
            foreach (var bank in Banks)
            {
                if (bank == null || bank.mist == null) continue;
                if (buffer.Length < bank.mist.main.maxParticles) buffer = new ParticleSystem.Particle[bank.mist.main.maxParticles];
                int n = bank.mist.GetParticles(buffer);
                float reach = radius + 3f; // banks are several meters wide
                for (int i = 0; i < n; i++)
                {
                    Vector3 away = buffer[i].position - center;
                    away.y = 0f;
                    float d = away.magnitude;
                    if (d > reach || d < 0.01f) continue;
                    away /= d;
                    Vector3 push = (away + Vector3.Cross(Vector3.up, away) * swirl) * strength * (1f - d / reach);
                    buffer[i].velocity = Vector3.ClampMagnitude(buffer[i].velocity + push, 7f);
                }
                bank.mist.SetParticles(buffer, n);
                bank.stirred = 3f;
            }
        }

        private void OnEnable() => Banks.Add(this);
        private void OnDisable() => Banks.Remove(this);

        private void LateUpdate()
        {
            if (stirred <= 0f || mist == null) return;
            stirred -= Time.deltaTime;
            if (buffer.Length < mist.main.maxParticles) buffer = new ParticleSystem.Particle[mist.main.maxParticles];
            int n = mist.GetParticles(buffer);
            float keep = stirred <= 0f ? 0f : Mathf.Exp(-1.6f * Time.deltaTime);
            for (int i = 0; i < n; i++) buffer[i].velocity *= keep;
            mist.SetParticles(buffer, n);
        }

        private void Start()
        {
            const float life = 24f;
            var ps = VfxKit.NewSystem("Mist", VfxArt.SmokeMat, transform);
            mist = ps;
            var main = ps.main;
            main.loop = true;
            main.duration = life;
            main.prewarm = true;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = life;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = color;
            var emission = ps.emission;
            emission.rateOverTime = count / life;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = area;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = wind.x;
            velocity.y = wind.y;
            velocity.z = wind.z;
            var over = ps.colorOverLifetime;
            over.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            over.color = gradient;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.maxParticleSize = 3f;
            renderer.sortingFudge = 40f; // behind spell particles
            if (VfxArt.Realistic && VfxArt.HasRealSmoke)
            {
                // A bank of mist holds one grown frame: playing the sheet would swell and fade it twice.
                var sheet = ps.textureSheetAnimation;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            }
            ps.Play();
        }
    }
}
