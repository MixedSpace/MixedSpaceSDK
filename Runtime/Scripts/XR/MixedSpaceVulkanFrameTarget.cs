#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;

namespace MixedSpace
{
    internal sealed class MixedSpaceVulkanFrameTarget : IDisposable
    {
        internal delegate IntPtr GetRenderEvent(out int id);
        private readonly GetRenderEvent getRenderEvent;
        private IntPtr callback;
        private int eventId;
        private float nextProbe;
        private bool unavailable, reported;
        internal bool Active => submitted;
        private readonly CommandBuffer commands = new CommandBuffer { name = "MixedSpace Frame" };
        private RenderTexture layer;
        private bool submitted;
        private readonly IntPtr gles;
        private int renderedFrame = -1;

        internal MixedSpaceVulkanFrameTarget(IntPtr glesEvent)
        {
            gles = glesEvent;
        }

        internal MixedSpaceVulkanFrameTarget(GetRenderEvent getEvent)
        {
            getRenderEvent = getEvent;
        }

        private bool TryBind()
        {
            if (callback != IntPtr.Zero) return true;
            if (unavailable || Time.realtimeSinceStartup < nextProbe) return false;
            try
            {
                callback = getRenderEvent(out eventId);
                if (callback != IntPtr.Zero) return true;
                nextProbe = Time.realtimeSinceStartup + 0.5f;
                if (!reported)
                {
                    Debug.LogWarning("[MixedSpace] Waiting for the Unity Vulkan plugin. Check Load on startup and native exports.");
                    reported = true;
                }
            }
            catch (Exception ex) when (ex is EntryPointNotFoundException || ex is DllNotFoundException)
            {
                Debug.LogWarning("[MixedSpace] The installed native library does not include Unity Vulkan support.");
                unavailable = true;
            }
            return false;
        }

        internal RenderTexture Prepare(int w, int h, CommandBuffer cameraCommands = null, Material clearPass = null)
        {
            if (!SplashScreen.isFinished || w < 1 || h < 1 || w > 32767 || h > 32767) return null;
            if (gles == IntPtr.Zero && !TryBind()) return null;
            if (cameraCommands == null && renderedFrame == Time.frameCount && layer && layer.IsCreated() &&
                layer.width == w && layer.height == h) return layer;
            if (layer == null || layer.width != w || layer.height != h || !layer.IsCreated())
            {
                DropLayer();
                var format = GraphicsFormat.R8G8B8A8_UNorm;
                layer = new RenderTexture(w, h, 0, format)
                {
                    name = "MixedSpace Frame Layer",
                    antiAliasing = 1,
                    useMipMap = false,
                    autoGenerateMips = false,
                    wrapMode = TextureWrapMode.Clamp
                };
                if (!layer.Create()) { DropLayer(); return null; }
            }
            if (cameraCommands != null)
            {
                RecordLayer(cameraCommands, w, h, clearPass);
                submitted = true;
                renderedFrame = -1;
                return layer;
            }
            var previous = RenderTexture.active;
            try
            {
                commands.Clear();
                RecordLayer(commands, w, h);
                Graphics.ExecuteCommandBuffer(commands);
                submitted = true;
                renderedFrame = Time.frameCount;
                return layer;
            }
            finally { RenderTexture.active = previous; }
        }

        private void RecordLayer(CommandBuffer cmd, int w, int h, Material clearPass = null)
        {
            cmd.SetRenderTarget(layer, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
            cmd.SetViewport(new Rect(0, 0, w, h));
            if (clearPass && gles == IntPtr.Zero)
                cmd.DrawProcedural(Matrix4x4.identity, clearPass, 1, MeshTopology.Triangles, 3, 1);
            else
                cmd.ClearRenderTarget(false, true, Color.clear);
            if (gles != IntPtr.Zero)
                cmd.IssuePluginEvent(gles, 1);
            else
                cmd.IssuePluginEventAndData(callback, eventId, new IntPtr((h << 16) | w));
        }

        internal void Submit()
        {
            int w = Screen.width, h = Screen.height;
            if (Prepare(w, h) == null) return;
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = null;
                GL.PushMatrix();
                try
                {
                    GL.LoadPixelMatrix(0, w, h, 0);
                    Graphics.DrawTexture(new Rect(0, 0, w, h), layer,
                        new Rect(0f, 1f, 1f, -1f), 0, 0, 0, 0);
                }
                finally { GL.PopMatrix(); }
            }
            finally { RenderTexture.active = previous; }
        }

        private void DropLayer()
        {
            commands.Clear();
            if (layer == null) return;
            UnityEngine.Object.Destroy(layer);
            layer = null;
        }

        internal void Pause()
        {
            var previous = RenderTexture.active;
            try
            {
                if (submitted && layer != null && layer.IsCreated())
                {
                    commands.Clear();
                    commands.SetRenderTarget(layer);
                    if (gles != IntPtr.Zero)
                        commands.IssuePluginEvent(gles, 2);
                    else
                        commands.IssuePluginEventAndData(callback, eventId, IntPtr.Zero);
                    Graphics.ExecuteCommandBuffer(commands);
                }
            }
            finally
            {
                RenderTexture.active = previous;
                submitted = false;
                renderedFrame = -1;
                callback = IntPtr.Zero;
                nextProbe = 0;
                DropLayer();
            }
        }

        internal void Dispose(bool sendRelease)
        {
            if (sendRelease) Pause();
            else DropLayer();
            commands.Release();
        }

        public void Dispose() => Dispose(true);
    }
}
#endif
