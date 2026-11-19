using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Snowrail.Rendering
{
    /// <summary>
    /// 纸感后期：把画面压成「羊皮纸上的手绘」。
    /// 只改最终像素，不动任何资产；关掉这个 Feature 就回到原样。
    /// 挂法：Assets/Settings/URP-HighFidelity-Renderer.asset → Add Renderer Feature → Parchment Post。
    /// </summary>
    public sealed class ParchmentPostFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public sealed class Settings
        {
            [Tooltip("色块阶数。4~6 像手绘，10 以上接近原图。")]
            [Range(2f, 24f)] public float bands = 5f;

            [Tooltip("墨线强度。0 = 不描边。")]
            [Range(0f, 1f)] public float inkAmount = 0.35f;

            [Tooltip("墨线灵敏度。调小 = 更多边缘被描。")]
            [Range(0f, 0.3f)] public float inkThreshold = 0.10f;

            [Tooltip("纸纤维强度。")]
            [Range(0f, 2f)] public float paperAmount = 0.65f;

            [Tooltip("暗角强度。")]
            [Range(0f, 2f)] public float vignette = 0.75f;

            [Tooltip("纸底色，往这个颜色偏。")]
            public Color warm = new Color(0.94f, 0.87f, 0.72f, 1f);

            [Tooltip("留空则自动找 Snowrail/ParchmentPost。")]
            public Shader shader;
        }

        public Settings settings = new Settings();

        private Material m_Material;
        private ParchmentPass m_Pass;

        public override void Create()
        {
            Shader sh = settings.shader != null ? settings.shader : Shader.Find("Snowrail/ParchmentPost");
            if (sh == null || !sh.isSupported)
            {
                m_Pass = null;
                return;
            }

            if (m_Material == null)
            {
                m_Material = CoreUtils.CreateEngineMaterial(sh);
                m_Material.hideFlags = HideFlags.HideAndDontSave;
            }

            m_Pass = new ParchmentPass();
            m_Pass.Setup(m_Material, settings);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (m_Pass == null || m_Material == null)
            {
                return;
            }

            if (renderingData.cameraData.cameraType == CameraType.Preview)
            {
                return;
            }

            m_Pass.Setup(m_Material, settings);
            renderer.EnqueuePass(m_Pass);
        }

        protected override void Dispose(bool disposing)
        {
            m_Pass?.Dispose();
            m_Pass = null;

            if (m_Material != null)
            {
                CoreUtils.Destroy(m_Material);
                m_Material = null;
            }
        }

        private sealed class ParchmentPass : ScriptableRenderPass
        {
            private const string k_Name = "Parchment Post";
            private static readonly int kBands = Shader.PropertyToID("_Bands");
            private static readonly int kInk = Shader.PropertyToID("_InkAmount");
            private static readonly int kInkThreshold = Shader.PropertyToID("_InkThreshold");
            private static readonly int kPaper = Shader.PropertyToID("_PaperAmount");
            private static readonly int kVignette = Shader.PropertyToID("_Vignette");
            private static readonly int kWarm = Shader.PropertyToID("_WarmColor");

            private static readonly int kBlitTexture = Shader.PropertyToID("_BlitTexture");
            private static readonly int kBlitScaleBias = Shader.PropertyToID("_BlitScaleBias");
            private static readonly MaterialPropertyBlock s_Props = new MaterialPropertyBlock();

            private Material m_Mat;
            private RTHandle m_Copy;

            public ParchmentPass()
            {
                profilingSampler = new ProfilingSampler(k_Name);
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            }

            public void Setup(Material mat, Settings s)
            {
                m_Mat = mat;
                if (m_Mat == null || s == null)
                {
                    return;
                }

                m_Mat.SetFloat(kBands, Mathf.Max(2f, s.bands));
                m_Mat.SetFloat(kInk, Mathf.Clamp01(s.inkAmount));
                m_Mat.SetFloat(kInkThreshold, Mathf.Max(0f, s.inkThreshold));
                m_Mat.SetFloat(kPaper, Mathf.Max(0f, s.paperAmount));
                m_Mat.SetFloat(kVignette, Mathf.Max(0f, s.vignette));
                m_Mat.SetColor(kWarm, s.warm);
            }

            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
            {
                ResetTarget();

                RenderTextureDescriptor desc = renderingData.cameraData.cameraTargetDescriptor;
                desc.msaaSamples = 1;
                desc.depthBufferBits = 0;
                RenderingUtils.ReAllocateIfNeeded(ref m_Copy, desc, name: "_ParchmentCopy");
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (m_Mat == null || m_Copy == null)
                {
                    return;
                }

                RTHandle target = renderingData.cameraData.renderer.cameraColorTargetHandle;
                if (target == null)
                {
                    return;
                }

                CommandBuffer cmd = CommandBufferPool.Get(k_Name);

                using (new ProfilingScope(cmd, profilingSampler))
                {
                    CoreUtils.SetRenderTarget(cmd, m_Copy);
                    Blitter.BlitTexture(cmd, target, new Vector4(1f, 1f, 0f, 0f), 0f, false);

                    s_Props.Clear();
                    s_Props.SetTexture(kBlitTexture, m_Copy);
                    s_Props.SetVector(kBlitScaleBias, new Vector4(1f, 1f, 0f, 0f));

                    CoreUtils.SetRenderTarget(cmd, target);
                    cmd.DrawProcedural(Matrix4x4.identity, m_Mat, 0, MeshTopology.Triangles, 3, 1, s_Props);
                }

                // Execute after the scope closes, so the profiler's EndSample is in the buffer too
                // (executing inside the scope left every frame with an unmatched "Parchment Post" BeginSample).
                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }

            public void Dispose()
            {
                m_Copy?.Release();
                m_Copy = null;
            }
        }
    }
}
