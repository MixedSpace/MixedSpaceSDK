#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace MixedSpace
{
    internal sealed class EyeFrameComposer : IDisposable
    {
        private static readonly int LayerId = Shader.PropertyToID("_MSLayer");
        private readonly Material material;
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private readonly CommandBuffer buffer = new CommandBuffer { name = "MixedSpace XR views" };
        private readonly MixedSpaceVulkanFrameTarget[] targets = new MixedSpaceVulkanFrameTarget[2];
        private readonly IntPtr gles;
        private readonly MixedSpaceVulkanFrameTarget.GetRenderEvent getEvent;
        private int width, height, frame = -1;
        private uint drawn;

        internal EyeFrameComposer(IntPtr glesEvent, MixedSpaceVulkanFrameTarget.GetRenderEvent getVulkan)
        {
            gles = glesEvent;
            getEvent = getVulkan;
            var shader = Resources.Load<Shader>("MixedSpace/ComposeEye");
            if (shader && shader.isSupported)
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            else
                Debug.LogError("[MixedSpace] Missing or unsupported eye composition shader.");
        }

        internal bool Record(CommandBuffer cmd, RenderTargetIdentifier surface, Rect rect, int slice = -1,
            bool cameraPass = false)
        {
            int w = Mathf.RoundToInt(rect.width), h = Mathf.RoundToInt(rect.height);
            if (!material || w < 1 || h < 1) return false;
            if (frame != Time.frameCount)
            {
                width = w;
                height = h;
                frame = Time.frameCount;
                drawn = 0;
            }
            int slot = w == width && h == height ? 0 : 1;
            var target = targets[slot] ??= gles != IntPtr.Zero
                ? new MixedSpaceVulkanFrameTarget(gles) : new MixedSpaceVulkanFrameTarget(getEvent);
            var texture = target.Prepare(w, h, cameraPass ? cmd : null, material);
            if (!texture) return false;
            if (slice >= 0) surface = new RenderTargetIdentifier(surface, 0, CubemapFace.Unknown, slice);
            cmd.SetRenderTarget(surface, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
            cmd.SetViewport(rect);
            properties.SetTexture(LayerId, texture);
            cmd.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1, properties);
            return true;
        }

        internal void SubmitDisplay(Camera camera, XRDisplaySubsystem display, bool allEyes)
        {
            if (!display.running || !SplashScreen.isFinished) return;
            int passes = display.GetRenderPassCount();
            int currentEye = allEyes ? 2 : (int)camera.stereoActiveEye;
            int view = 0;
            buffer.Clear();
            bool hasCommands = false;
            for (int i = 0; i < passes; i++)
            {
                display.GetRenderPass(i, out var pass);
                var desc = pass.renderTargetDesc;
                int widthPixels = desc.width;
                int heightPixels = desc.height;
#if UNITY_6000_6_OR_NEWER
                if (pass.renderTargetScaledWidth > 0) widthPixels = (int)pass.renderTargetScaledWidth;
                if (pass.renderTargetScaledHeight > 0) heightPixels = (int)pass.renderTargetScaledHeight;
#endif
                int count = pass.GetRenderParameterCount();
                for (int j = 0; j < count && view < 32; j++, view++)
                {
                    if (passes == 2 && count == 1 && currentEye < 2 && currentEye != i) continue;
                    uint bit = 1u << view;
                    if (frame == Time.frameCount && (drawn & bit) != 0) continue;
                    pass.GetRenderParameter(camera, j, out var param);
                    int slice = -1;
                    if (desc.dimension == TextureDimension.Tex2DArray)
                    {
                        slice = param.textureArraySlice;
                        if (slice < 0 || slice >= desc.volumeDepth) continue;
                    }
                    else if (desc.dimension != TextureDimension.Tex2D) continue;

                    Rect vp = param.viewport;
                    Rect rect = Rect.MinMaxRect(
                        Mathf.RoundToInt(Mathf.Clamp01(vp.xMin) * widthPixels),
                        Mathf.RoundToInt(Mathf.Clamp01(vp.yMin) * heightPixels),
                        Mathf.RoundToInt(Mathf.Clamp01(vp.xMax) * widthPixels),
                        Mathf.RoundToInt(Mathf.Clamp01(vp.yMax) * heightPixels));
                    if (!Record(buffer, pass.renderTarget, rect, slice)) continue;
                    drawn |= bit;
                    hasCommands = true;
                }
            }
            if (hasCommands)
            {
                var previous = RenderTexture.active;
                try { Graphics.ExecuteCommandBuffer(buffer); }
                finally { RenderTexture.active = previous; }
            }
        }

        internal void Pause()
        {
            buffer.Clear();
            frame = -1;
            drawn = 0;
            foreach (var target in targets) target?.Pause();
        }

        internal void Dispose(bool sendRelease)
        {
            buffer.Release();
            foreach (var target in targets) target?.Dispose(sendRelease);
            if (material) UnityEngine.Object.Destroy(material);
        }

        public void Dispose() => Dispose(true);
    }
}
#endif
