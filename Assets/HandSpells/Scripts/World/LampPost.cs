using System.Collections;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Street lamp: lightning overloads it (flash, sparks, dark, flicker back), heavy impacts
    /// nearby make it flicker, light magic makes it glow brighter for a moment.
    /// </summary>
    public class LampPost : MonoBehaviour, IEnvReactive
    {
        [SerializeField] private Light lamp;
        [SerializeField] private Transform bulb;
        [SerializeField] private float intensity = 3f;

        private float boost;
        private bool busy;

        private void Awake()
        {
            if (lamp == null) lamp = GetComponentInChildren<Light>();
            if (bulb == null && lamp != null) bulb = lamp.transform;
            if (lamp != null) lamp.intensity = intensity;
        }

        public void React(in EnvHit hit)
        {
            if (lamp == null || busy) return;
            float k = hit.Falloff(bulb.position, 3f);
            if (hit.Has(EnvFlags.Shock) && k > 0f) StartCoroutine(Overload());
            else if (hit.Has(EnvFlags.Radiant) && k > 0f) boost = Mathf.Max(boost, 2f * k);
            else if (hit.Strong && k > 0.25f && hit.Power > 1f) StartCoroutine(Shaken());
        }

        private IEnumerator Overload()
        {
            busy = true;
            lamp.intensity = intensity * 6f;
            VfxKit.Burst(bulb.position, Quaternion.LookRotation(Vector3.down), new BurstSpec
            {
                Count = 40, ColorA = Color.white, ColorB = new Color(1f, 0.8f, 0.4f), Speed = new Vector2(2f, 6f),
                Size = new Vector2(0.015f, 0.04f), Life = new Vector2(0.4f, 1.1f), Gravity = 1f, ConeAngle = 70f,
                Radius = 0.1f, Stretched = true, Drag = 0.5f, Material = VfxKit.Hot
            });
            ProceduralAudio.Play(SfxKind.Zap, bulb.position, 0.8f, 1.4f);
            yield return new WaitForSeconds(0.12f);
            lamp.intensity = 0f;
            yield return new WaitForSeconds(Random.Range(2.5f, 4f));
            yield return Flicker(0.8f);
            busy = false;
        }

        private IEnumerator Shaken()
        {
            busy = true;
            yield return Flicker(0.35f);
            busy = false;
        }

        private IEnumerator Flicker(float duration)
        {
            for (float t = 0f; t < duration; t += 0.05f)
            {
                lamp.intensity = Random.value < 0.5f ? 0f : intensity * Random.Range(0.4f, 1.1f);
                yield return new WaitForSeconds(0.05f);
            }
            lamp.intensity = intensity;
        }

        private void Update()
        {
            if (busy || lamp == null) return;
            boost = Mathf.MoveTowards(boost, 0f, Time.deltaTime * 1.2f);
            lamp.intensity = intensity * (1f + boost);
        }
    }
}
