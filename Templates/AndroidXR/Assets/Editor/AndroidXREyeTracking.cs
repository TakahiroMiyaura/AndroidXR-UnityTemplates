// Copyright (c) 2026 Takahiro Miyaura
// SPDX-License-Identifier: BSL-1.0
// Distributed under the Boost Software License, Version 1.0.
// See https://www.boost.org/LICENSE_1_0.txt

using UnityEditor;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

/// <summary>
/// Android の OpenXR 設定で Eye Gaze Interaction Profile を ON / OFF する（Tools/Android XR/Enable・Disable Eye Tracking）。
/// テンプレートでは OFF。ON にすると、どのシーンでも起動時にアイトラッキングの許可を求められる。
///
/// Toggles the Eye Gaze Interaction Profile in the Android OpenXR settings (Tools/Android XR/Enable・Disable Eye Tracking).
/// It is OFF in the templates. When ON, the app asks for eye tracking permission at startup in every scene.
/// </summary>
public static class AndroidXREyeTracking
{
    const string EnableMenu = "Tools/Android XR/Enable Eye Tracking";
    const string DisableMenu = "Tools/Android XR/Disable Eye Tracking";

    [MenuItem(EnableMenu)]
    static void Enable() => Set(true);

    [MenuItem(DisableMenu)]
    static void Disable() => Set(false);

    [MenuItem(EnableMenu, true)]
    static bool CanEnable() => Feature() is { enabled: false };

    [MenuItem(DisableMenu, true)]
    static bool CanDisable() => Feature() is { enabled: true };

    static OpenXRSettings Settings => OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);

    /// <summary>Android の Eye Gaze Interaction Profile を返す（無ければ null）。</summary>
    static EyeGazeInteraction Feature()
    {
        var settings = Settings;
        return settings != null ? settings.GetFeature<EyeGazeInteraction>() : null;
    }

    /// <summary>Eye Gaze Interaction Profile を ON / OFF して保存する。</summary>
    static void Set(bool on)
    {
        var feature = Feature();
        if (feature == null)
        {
            Debug.LogWarning("[AndroidXREyeTracking] Eye Gaze Interaction Profile was not found in the Android OpenXR settings.");
            return;
        }
        feature.enabled = on;
        EditorUtility.SetDirty(Settings);
        AssetDatabase.SaveAssets();
        Debug.Log($"[AndroidXREyeTracking] Eye Gaze Interaction Profile (Android): {(on ? "ON" : "OFF")}. Rebuild the app to apply.");
    }
}
