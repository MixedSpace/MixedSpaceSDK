#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
using System;
using UnityEngine;
#if UNITY_IOS
using System.Runtime.InteropServices;
#else
using UnityEngine.Rendering;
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
        private readonly AndroidFrameRouter router;
        private readonly IMixedSpaceEyeCameraProvider provider;

        internal MixedSpaceFrameBinding(MixedSpaceSDK owner)
        {
            provider = owner.Platform as IMixedSpaceEyeCameraProvider;
            router = new AndroidFrameRouter(owner, MixedSpaceXrLocNative.GetFrameCallback, MixedSpaceXrLocNative.GetVulkanFrameCallback,
                provider != null ? (Func<Camera, int>)ResolveEye : null, provider != null);
        }

        private int ResolveEye(Camera camera)
        {
            if (!provider.TryGetEye(camera, out var eye)) return -1;
            return eye == Camera.StereoscopicEye.Left ? 0 : 1;
        }

        internal void SetPaused(bool paused) => router?.SetPaused(paused);

        public void Dispose() => router?.Dispose();
#endif
    }
}
#endif
