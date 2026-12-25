using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LHAN.Core
{
    [DefaultExecutionOrder(-1000)]
    public sealed class GameRoot : MonoBehaviour
    {
        public const float RenderScale = 0.8f;

        public static GameRoot Instance { get; private set; }

        private RenderPipelineAsset originalPipeline;
        private RenderPipelineAsset scaledPipeline;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Time.fixedDeltaTime = 0.02f;

            LhanLayers.ConfigureCollisionMatrix();

            ApplyRenderScale();
        }

        private void ApplyRenderScale()
        {
            originalPipeline = QualitySettings.renderPipeline;
            if (originalPipeline == null) return;
            scaledPipeline = Instantiate(originalPipeline);
            scaledPipeline.name = originalPipeline.name + " (LHAN render scale 0.8)";
            if (scaledPipeline is UniversalRenderPipelineAsset urp)
                urp.renderScale = RenderScale;
            QualitySettings.renderPipeline = scaledPipeline;
        }

        private void RestorePipeline()
        {
            if (scaledPipeline == null) return;
            if (QualitySettings.renderPipeline == scaledPipeline)
                QualitySettings.renderPipeline = originalPipeline;
            Destroy(scaledPipeline);
            scaledPipeline = null;
        }

        private void OnDestroy()
        {
            RestorePipeline();
            if (Instance == this) Instance = null;
        }

        private void OnApplicationQuit() => RestorePipeline();
    }
}
