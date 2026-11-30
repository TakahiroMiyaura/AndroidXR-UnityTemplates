// Copyright (c) 2026 Takahiro Miyaura
// SPDX-License-Identifier: BSL-1.0
// Distributed under the Boost Software License, Version 1.0.
// See https://www.boost.org/LICENSE_1_0.txt

using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

/// <summary>
/// Android の権限が許可されてから、指定したコンポーネントを有効にする。
/// 空間認識やオクルージョンのように SCENE_UNDERSTANDING_FINE が要るコンポーネントはシーンでは無効にしておき、これで有効にする。
/// Editor では許可を求めずにすぐ有効にする。
///
/// Enables the target components after an Android permission is granted.
/// Keep components that need SCENE_UNDERSTANDING_FINE (meshing, occlusion) disabled in the scene and list them here.
/// In the Editor they are enabled immediately.
/// </summary>
public class EnableAfterPermission : MonoBehaviour
{
    [SerializeField] string permission = "android.permission.SCENE_UNDERSTANDING_FINE";
    [SerializeField] Behaviour[] targets = new Behaviour[0];

    void Start()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (Permission.HasUserAuthorizedPermission(permission))
        {
            EnableTargets();
            return;
        }
        var callbacks = new PermissionCallbacks();
        callbacks.PermissionGranted += granted => { if (granted == permission) EnableTargets(); };
        callbacks.PermissionDenied += denied => Debug.LogWarning($"[EnableAfterPermission] {denied} was denied. {targets.Length} component(s) stay disabled.");
        Permission.RequestUserPermission(permission, callbacks);
#else
        EnableTargets();
#endif
    }

    /// <summary>targets のコンポーネントをすべて有効にする。</summary>
    void EnableTargets()
    {
        foreach (var target in targets)
        {
            if (target == null) continue;
            target.enabled = true;
            Debug.Log($"[EnableAfterPermission] {permission} granted. Enabled {target.GetType().Name} on {target.name}");
        }
    }
}
