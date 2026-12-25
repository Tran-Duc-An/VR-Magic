using LHAN.Player;
using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>Thang Long: the cannon fire once more and the brick wall comes down, opening the way.</summary>
    public sealed class WallFall : BattleMoment
    {
        private const float ShotAt = 1.1f;
        [SerializeField] private Transform[] bricks = new Transform[0];
        [SerializeField] private Flames[] muzzles = new Flames[0];
        [SerializeField] private Transform dust;
        [SerializeField] private float side = 7f;
        private Vector3[] home;
        private Quaternion[] turn;
        private bool shaken;

        public override float HoldSeconds => 5f;
        public override float LateLineAt => 3f;

        private void Awake()
        {
            home = System.Array.ConvertAll(bricks, b => b.localPosition);
            turn = System.Array.ConvertAll(bricks, b => b.localRotation);
            foreach (var muzzle in muzzles) muzzle.strength = 0f;
            if (dust != null) dust.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!Started) return;
            float t = Elapsed;
            for (int i = 0; i < muzzles.Length; i++)
                muzzles[i].strength = Mathf.Clamp01(1f - Mathf.Abs(t - 0.25f - i * 0.3f) * 5f);
            if (!shaken && t > ShotAt && t < 60f)
            {
                shaken = true;
                FindFirstObjectByType<ThirdPersonCameraRig>()?.ShakeBossSlam();
            }
            for (int i = 0; i < bricks.Length; i++)
            {
                // Each block is thrown a little toward the city and to one side, then lies as rubble beside the way.
                float r = Mathf.Repeat(i * 0.618f, 1f), k = Mathf.Max(0f, t - ShotAt - (1f - home[i].y / 9f) * 0.35f - r * 0.2f);
                float rest = 0.25f + r * 0.5f, away = Mathf.Sign(home[i].z == 0f ? r - 0.5f : home[i].z);
                float fall = home[i].y - 6.5f * k * k + 1.2f * k * r;
                float land = Mathf.Sqrt(Mathf.Max(0.01f, home[i].y / 6.5f)) + 0.15f;
                float go = Mathf.Clamp01(k / land);
                float z = Mathf.Lerp(home[i].z, away * (side * (0.75f + r * 0.6f)), go);
                bricks[i].localPosition = new Vector3(home[i].x + go * (r * 5f - 1f), Mathf.Max(rest, fall), z);
                bricks[i].localRotation = turn[i] * Quaternion.Euler(go * r * 200f, go * 90f * r, go * (r - 0.5f) * 160f);
            }
            if (dust == null) return;
            float cloud = (t - ShotAt) / 5f;
            dust.gameObject.SetActive(cloud > 0f && cloud < 1f);
            dust.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.6f, Mathf.Sqrt(Mathf.Clamp01(cloud))) * (1f - Mathf.Clamp01(cloud * 4f - 3f));
        }
    }
}
