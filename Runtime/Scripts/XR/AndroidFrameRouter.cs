#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace MixedSpace
{
    internal sealed class AndroidFrameRouter : IDisposable
    {
        private readonly MonoBehaviour owner;
        private readonly Func<IntPtr> getGles;
        private IntPtr gles;
        private GraphicsDeviceType api;
        private bool ready, missingGles;
        private float nextProbe;
        private readonly MixedSpaceVulkanFrameTarget.GetRenderEvent vulkan;
        private readonly Func<Camera, int> getEye;
        private readonly bool explicitEyes;
        private readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
        private readonly Camera[] cameras = new Camera[2];
        private readonly CommandBuffer[] eyes = new CommandBuffer[2];
        private XRDisplaySubsystem display;
        private Camera srpView;
        private int srpFrame = -1;
        private EyeFrameComposer composer;
        private MixedSpaceVulkanFrameTarget phone;
        private Coroutine loop;
        private CommandBuffer srpBuffer;
        private bool submitted, paused, openXR;
        private int displayFrame = -1, eyeFrame = -1;

        internal AndroidFrameRouter(MonoBehaviour host, Func<IntPtr> getGlesEvent,
            MixedSpaceVulkanFrameTarget.GetRenderEvent getVulkan, Func<Camera, int> eyeIndex, bool eyeOnly)
        {
            owner = host;
            getGles = getGlesEvent;
            vulkan = getVulkan;
            getEye = eyeIndex;
            explicitEyes = eyeOnly;
            Camera.onPreCull += BeforeCamera;
            Camera.onPostRender += AfterCamera;
            RenderPipelineManager.beginCameraRendering += BeforeSrpCamera;
            RenderPipelineManager.endCameraRendering += AfterSrpCamera;
            RenderPipelineManager.endContextRendering += FinishSrpViews;
            loop = owner.StartCoroutine(EndFrames());
        }

        private bool RefreshRoute()
        {
            if (paused) return false;
            if (displayFrame == Time.frameCount) return ready;
            displayFrame = Time.frameCount;
            var active = SystemInfo.graphicsDeviceType;
            var previousDisplay = display;
            displays.Clear();
            SubsystemManager.GetSubsystems(displays);
            display = null;
            openXR = false;
            foreach (var d in displays)
            {
                if (!d.running) continue;
                display = d;
                if (d.subsystemDescriptor.id == "OpenXR Display")
                {
                    openXR = true;
                    break;
                }
            }

            if (api != active || previousDisplay != display)
            {
                ClearTargets(false);
                api = active;
                nextProbe = 0;
            }
            if (api == GraphicsDeviceType.Vulkan) return ready = true;
            if (api != GraphicsDeviceType.OpenGLES3) return ready = false;
            if (gles != IntPtr.Zero) return ready = true;
            if (missingGles || Time.realtimeSinceStartup < nextProbe) return ready = false;
            try
            {
                gles = getGles();
                if (gles == IntPtr.Zero) nextProbe = Time.realtimeSinceStartup + 0.5f;
            }
            catch (Exception ex) when (ex is EntryPointNotFoundException || ex is DllNotFoundException)
            {
                missingGles = true;
                Debug.LogError("[MixedSpace] Unable to bind the GLES renderer. " + ex.Message);
            }
            return ready = gles != IntPtr.Zero;
        }

        private EyeFrameComposer Composer => composer ??= new EyeFrameComposer(gles, vulkan);

        private IEnumerator EndFrames()
        {
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                if (!RefreshRoute()) continue;
                if (display != null || explicitEyes || eyeFrame == Time.frameCount)
                {
                    if (phone != null && phone.Active) phone.Pause();
                    continue;
                }
                if (gles != IntPtr.Zero)
                {
                    GL.IssuePluginEvent(gles, 1);
                    submitted = true;
                }
                else (phone ??= new MixedSpaceVulkanFrameTarget(vulkan)).Submit();
            }
        }

        private void BeforeCamera(Camera camera)
        {
            if (GraphicsSettings.currentRenderPipeline == null) PrepareEye(camera, false);
        }

        private void BeforeSrpCamera(ScriptableRenderContext context, Camera camera) => PrepareEye(camera, true);

        private void PrepareEye(Camera camera, bool srp)
        {
            if (!camera || !RefreshRoute() || getEye == null) return;
            int index = getEye(camera);
            if (index < 0 || index > 1)
            {
                for (int i = 0; i < 2; i++) if (cameras[i] == camera) Detach(i);
                return;
            }
            eyeFrame = Time.frameCount;
            if (srp)
            {
                if (cameras[index]) Detach(index);
                return;
            }
            if (cameras[index] != camera)
            {
                Detach(index);
                cameras[index] = camera;
                eyes[index] = new CommandBuffer { name = "MixedSpace Camera View" };
                camera.AddCommandBuffer(CameraEvent.AfterEverything, eyes[index]);
            }
            var cmd = eyes[index];
            cmd.Clear();
            RecordCamera(camera, cmd);
        }

        private bool RecordCamera(Camera camera, CommandBuffer cmd)
        {
            var texture = camera.targetTexture;
            var rect = texture ? new Rect(0, 0, texture.width, texture.height) : camera.pixelRect;
            if (rect.width < 1 || rect.height < 1) return false;
            if (gles == IntPtr.Zero)
            {
                var target = texture ? new RenderTargetIdentifier(texture)
                    : new RenderTargetIdentifier(BuiltinRenderTextureType.CameraTarget);
                return Composer.Record(cmd, target, rect, cameraPass: true);
            }
            cmd.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            cmd.SetViewport(rect);
            cmd.IssuePluginEvent(gles, 1);
            submitted = true;
            return true;
        }

        private void AfterCamera(Camera camera)
        {
            if (GraphicsSettings.currentRenderPipeline == null) DrawDisplay(camera, false);
        }

        private void AfterSrpCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!camera || !RefreshRoute()) return;
            int i = getEye?.Invoke(camera) ?? -1;
            if (i >= 0 && i < 2)
            {
                eyeFrame = Time.frameCount;
                var cmd = srpBuffer ??= new CommandBuffer { name = "MixedSpace SRP View" };
                try
                {
                    var texture = camera.targetTexture;
                    RenderTargetIdentifier target = texture ? new RenderTargetIdentifier(texture) :
                        new RenderTargetIdentifier(BuiltinRenderTextureType.CameraTarget);
                    var rect = texture ? new Rect(0, 0, texture.width, texture.height) : camera.pixelRect;
                    if (Composer.Record(cmd, target, rect, cameraPass: true))
                    {
                        context.ExecuteCommandBuffer(cmd);
                        context.Submit();
                    }
                }
                finally { cmd.Clear(); }
                return;
            }
            DrawDisplay(camera, true);
        }

        private void FinishSrpViews(ScriptableRenderContext context, List<Camera> rendered)
        {
            Camera camera = srpView;
            srpView = null;
            if (paused || !camera || srpFrame != Time.frameCount || eyeFrame == Time.frameCount ||
                display == null || !display.running || openXR) return;
            Composer.SubmitDisplay(camera, display, true);
        }

        private void DrawDisplay(Camera camera, bool srp)
        {
            if (paused || explicitEyes || eyeFrame == Time.frameCount || !camera || !camera.isActiveAndEnabled ||
                camera.cameraType != CameraType.Game || !camera.stereoEnabled || camera.targetTexture) return;
            if (!RefreshRoute() || display == null || openXR) return;
            if (gles != IntPtr.Zero && display.subsystemDescriptor.id == "PICO Display")
            {
                GL.IssuePluginEvent(gles, 1);
                submitted = true;
                return;
            }
            if (srp)
            {
                if (srpFrame != Time.frameCount || !srpView || camera.CompareTag("MainCamera"))
                    srpView = camera;
                srpFrame = Time.frameCount;
                return;
            }
            Composer.SubmitDisplay(camera, display, false);
        }

        private void Detach(int i)
        {
            if (cameras[i] && eyes[i] != null) cameras[i].RemoveCommandBuffer(CameraEvent.AfterEverything, eyes[i]);
            cameras[i] = null;
            eyes[i]?.Release();
            eyes[i] = null;
        }

        private void ClearTargets(bool sendRelease)
        {
            for (int i = 0; i < 2; i++) Detach(i);
            srpView = null;
            srpFrame = eyeFrame = -1;
            srpBuffer?.Clear();
            composer?.Dispose(sendRelease);
            composer = null;
            phone?.Dispose(sendRelease);
            phone = null;
            if (sendRelease && submitted && gles != IntPtr.Zero) GL.IssuePluginEvent(gles, 2);
            submitted = ready = false;
            gles = IntPtr.Zero;
        }

        internal void SetPaused(bool value)
        {
            displayFrame = -1;
            nextProbe = 0;
            if (paused == value) return;
            paused = value;
            if (value)
            {
                ClearTargets(api == SystemInfo.graphicsDeviceType);
                display = null;
            }
        }

        public void Dispose()
        {
            Camera.onPreCull -= BeforeCamera;
            Camera.onPostRender -= AfterCamera;
            RenderPipelineManager.beginCameraRendering -= BeforeSrpCamera;
            RenderPipelineManager.endCameraRendering -= AfterSrpCamera;
            RenderPipelineManager.endContextRendering -= FinishSrpViews;
            if (owner && loop != null) owner.StopCoroutine(loop);
            loop = null;
            SetPaused(true);
            srpBuffer?.Release();
        }
    }
}
#endif
