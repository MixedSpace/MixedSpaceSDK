#if UNITY_EDITOR || UNITY_ANDROID
using System;
using UnityEngine;
using UnityEngine.XR.OpenXR.Features;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.XR.OpenXR.Features;
#endif

namespace MixedSpace
{
    /// <summary>将 OpenXR 眼图交给定位库处理。Routes OpenXR eye images through the localization library.</summary>
#if UNITY_EDITOR
    [OpenXRFeature(UiName = "MixedSpace OpenXR", Hidden = true,
        BuildTargetGroups = new[] { BuildTargetGroup.Android },
        Company = "MixedSpace", Desc = "Connects Android OpenXR eye images to the MixedSpace native runtime.",
        FeatureId = "com.ningfeng.mixedspace.openxr", Version = "1.0.0", OpenxrExtensionStrings = "")]
#endif
    public sealed class MixedSpaceOpenXRFeature : OpenXRFeature
    {
#if UNITY_EDITOR
        protected override void OnEnable()
        {
            base.OnEnable();
            if (EditorApplication.isPlayingOrWillChangePlaymode || enabled) return;

            enabled = true;
            if (EditorUtility.IsPersistent(this)) EditorUtility.SetDirty(this);
        }
#endif

        protected override IntPtr HookGetInstanceProcAddr(IntPtr function)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (function == IntPtr.Zero) return function;
            try
            {
                var hook = MixedSpaceXrLocNative.BindInstanceProc(function);
                if (hook != IntPtr.Zero) return hook;
                Debug.LogError("[MixedSpace] OpenXR frame callback is unavailable.");
            }
            catch (Exception error) when (error is DllNotFoundException || error is EntryPointNotFoundException)
            {
                Debug.LogError($"[MixedSpace] Failed to register the OpenXR frame callback. {error.Message}");
            }
#endif
            return function;
        }
    }
}
#endif
