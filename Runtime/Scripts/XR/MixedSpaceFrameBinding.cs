#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
using System;
using UnityEngine;
#if UNITY_IOS
using System.Runtime.InteropServices;
#else
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine.XR;
#endif

namespace MixedSpace
{
    /// <summary>Manages frame callbacks for the active SDK instance.</summary>
    internal sealed class MixedSpaceFrameBinding : IDisposable
    {
#if UNITY_IOS
        [DllImport("__Internal", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr UnityGetGLView();

        internal MixedSpaceFrameBinding(MixedSpaceSDK owner)
        {
            Application.focusChanged += OnFocus;
            UpdateView();
        }

        private void OnFocus(bool focused)
        {
            if (focused) UpdateView();
        }

        private void UpdateView()
        {
            Application.onBeforeRender -= UpdateView;
            var view = UnityGetGLView();
            if (view == IntPtr.Zero)
            {
                Application.onBeforeRender += UpdateView;
                return;
            }
            MixedSpaceXrLocNative.SetPlatformView(view);
        }

        internal void SetPaused(bool paused)
        {
            if (paused) Application.onBeforeRender -= UpdateView;
            else UpdateView();
        }

        public void Dispose()
        {
            Application.focusChanged -= OnFocus;
            Application.onBeforeRender -= UpdateView;
            MixedSpaceXrLocNative.SetPlatformView(IntPtr.Zero);
        }
#else
        private const int FrameEvent = 1;
        private const int EndEvent = 2;
        private readonly MixedSpaceSDK m_Owner;
        private readonly IntPtr m_Event;
        private readonly IMixedSpaceEyeCameraProvider m_Eyes;
        private readonly List<XRDisplaySubsystem> m_Displays = new List<XRDisplaySubsystem>();
        private readonly FrameTarget[] m_Targets;
        private readonly Coroutine m_FrameLoop;
        private bool m_Paused, m_Submitted, m_XrRunning, m_UseCameraEvents;
        private int m_DisplayFrame = -1;

        internal MixedSpaceFrameBinding(MixedSpaceSDK owner)
        {
            m_Owner = owner;
            // Vulkan eye images are handled exclusively by the OpenXR feature.
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.OpenGLES3) return;
            try
            {
                m_Event = MixedSpaceXrLocNative.GetFrameCallback();
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
            {
                MixedSpaceLogger.LogError($"Failed to load the xrloc render callback. {e.Message}");
                return;
            }
            if (m_Event == IntPtr.Zero)
            {
                MixedSpaceLogger.LogError("The xrloc render callback is unavailable.");
                return;
            }
            m_Eyes = owner.Platform as IMixedSpaceEyeCameraProvider;
            if (m_Eyes != null)
            {
                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    MixedSpaceLogger.LogError("The device eye cameras require the built-in render pipeline.");
                    return;
                }
                m_Targets = new[] { new FrameTarget(), new FrameTarget() };
                Camera.onPreCull += PrepareTarget;
                return;
            }

            Camera.onPostRender += AfterBuiltinCamera;
            RenderPipelineManager.endCameraRendering += AfterSrpCamera;
            m_FrameLoop = owner.StartCoroutine(ProcessFrames());
        }

        private void CheckDisplays()
        {
            if (m_DisplayFrame == Time.frameCount) return;
            m_DisplayFrame = Time.frameCount;
            m_Displays.Clear();
            SubsystemManager.GetSubsystems(m_Displays);
            m_UseCameraEvents = m_XrRunning = false;
            foreach (var display in m_Displays)
            {
                if (!display.running) continue;
                m_XrRunning = true;
                if (display.subsystemDescriptor.id == "PICO Display") m_UseCameraEvents = true;
            }
        }

        private IEnumerator ProcessFrames()
        {
            var frameEnd = new WaitForEndOfFrame();
            while (true)
            {
                yield return frameEnd;
                if (m_Paused) continue;
                CheckDisplays();
                if (!m_XrRunning) Submit();
            }
        }

        private void AfterBuiltinCamera(Camera camera)
        {
            if (GraphicsSettings.currentRenderPipeline == null) ProcessCamera(camera);
        }

        private void AfterSrpCamera(ScriptableRenderContext context, Camera camera) => ProcessCamera(camera);

        private void ProcessCamera(Camera camera)
        {
            if (m_Paused || !camera.isActiveAndEnabled || camera.cameraType != CameraType.Game ||
                !camera.stereoEnabled) return;
            CheckDisplays();
            if (m_UseCameraEvents) Submit();
        }

        private void Submit()
        {
            GL.IssuePluginEvent(m_Event, FrameEvent);
            m_Submitted = true;
        }

        private void PrepareTarget(Camera camera)
        {
            if (m_Paused || !m_Eyes.TryGetEye(camera, out var eye)) return;
            var target = m_Targets[(int)eye];
            if (target.Bind(camera, m_Event)) m_Submitted = true;
        }

        // Resolve the camera target at execution time because the vendor may rotate eye textures.
        private sealed class FrameTarget
        {
            private Camera m_Camera;
            private CommandBuffer m_Buffer;
            private Rect m_Rect;
            private bool m_Offscreen;

            internal bool Bind(Camera camera, IntPtr callback)
            {
                var texture = camera.targetTexture;
                var rect = texture ? new Rect(0, 0, texture.width, texture.height) : camera.pixelRect;
                if (rect.width < 1 || rect.height < 1) return false;
                if (m_Camera == camera && m_Rect == rect && m_Offscreen == (texture != null)) return true;

                Clear();
                m_Camera = camera;
                m_Rect = rect;
                m_Offscreen = texture != null;
                m_Buffer = new CommandBuffer { name = "MixedSpace XR Frame" };
                m_Buffer.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
                m_Buffer.SetViewport(rect);
                m_Buffer.IssuePluginEvent(callback, FrameEvent);
                camera.AddCommandBuffer(CameraEvent.AfterEverything, m_Buffer);
                return true;
            }

            internal void Clear()
            {
                if (m_Camera && m_Buffer != null)
                    m_Camera.RemoveCommandBuffer(CameraEvent.AfterEverything, m_Buffer);
                m_Buffer?.Release();
                m_Buffer = null;
                m_Camera = null;
            }
        }

        internal void SetPaused(bool paused)
        {
            m_Paused = paused;
            m_DisplayFrame = -1;
            if (!paused) return;
            if (m_Targets != null)
                foreach (var target in m_Targets) target.Clear();
            if (m_Submitted) GL.IssuePluginEvent(m_Event, EndEvent);
            m_Submitted = false;
        }

        public void Dispose()
        {
            Camera.onPreCull -= PrepareTarget;
            Camera.onPostRender -= AfterBuiltinCamera;
            RenderPipelineManager.endCameraRendering -= AfterSrpCamera;
            if (m_FrameLoop != null) m_Owner.StopCoroutine(m_FrameLoop);
            SetPaused(true);
        }
#endif
    }
}
#endif
