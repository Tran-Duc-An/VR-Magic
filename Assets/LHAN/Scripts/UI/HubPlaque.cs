using TMPro;
using UnityEngine;

namespace LHAN.UI
{
    /// <summary>Hub stone plaque showing best time and win count (§3.10, §5.11).</summary>
    public sealed class HubPlaque : MonoBehaviour
    {
        private TextMeshProUGUI bestLine;
        private TextMeshProUGUI winsLine;

        public static HubPlaque Create(Transform parent, Vector3 worldPosition, Vector3 facingPosition)
        {
            var root = new GameObject("HubPlaque");
            root.transform.SetParent(parent, true);
            root.transform.position = worldPosition;

            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "Slab";
            slab.transform.SetParent(root.transform, false);
            slab.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            slab.transform.localScale = new Vector3(1.7f, 1.1f, 0.18f);
            var collider = slab.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
            var renderer = slab.GetComponent<Renderer>();
            if (renderer != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader != null)
                    renderer.sharedMaterial = new Material(shader) { color = new Color(0.42f, 0.41f, 0.39f) };
            }

            var toFacing = facingPosition - worldPosition;
            toFacing.y = 0f;
            if (toFacing.sqrMagnitude > 0.001f)
                root.transform.rotation = Quaternion.LookRotation(-toFacing, Vector3.up);

            var plaque = root.AddComponent<HubPlaque>();
            plaque.bestLine = WorldLabel.Create(root.transform, "BestRunLabel",
                new Vector3(0f, 1.28f, -0.2f), string.Empty, 34, new Color(1f, 0.94f, 0.75f),
                new Vector2(300f, 70f));
            plaque.winsLine = WorldLabel.Create(root.transform, "WinsLabel",
                new Vector3(0f, 0.9f, -0.2f), string.Empty, 34, new Color(1f, 0.94f, 0.75f),
                new Vector2(300f, 70f));
            plaque.Refresh();
            return plaque;
        }

        private void Start() => Refresh();
        private void OnEnable() => Refresh();

        public void Refresh()
        {
            float best = PlayerPrefs.GetFloat("LHAN.Best.v1", 0f);
            int winsValue = PlayerPrefs.GetInt("LHAN.Wins.v1", 0);
            if (bestLine != null)
            {
                string formatted = best > 0f
                    ? $"{Mathf.FloorToInt(best / 60f):0}:{Mathf.FloorToInt(best % 60f):00}"
                    : "--:--";
                bestLine.text = string.Format(Strings.HubBestRun, formatted);
            }
            if (winsLine != null) winsLine.text = string.Format(Strings.HubWins, winsValue);
        }
    }
}
