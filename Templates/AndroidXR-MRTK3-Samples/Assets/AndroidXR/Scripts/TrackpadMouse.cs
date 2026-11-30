// Copyright (c) 2026 Takahiro Miyaura
// SPDX-License-Identifier: BSL-1.0
// Distributed under the Boost Software License, Version 1.0.
// See https://www.boost.org/LICENSE_1_0.txt

using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

/// <summary>
/// OpenXR のマウス（AndroidMouseInteraction）を探し、トラックパッドの値を読む。
/// デバイスは OS が MOUSE の入力に切り替わってから現れるので、見つかるまで 1 秒おきに探し直す。
/// click / secondaryClick / tertiaryClick は 1 / 2 / 3 本指のタップ、scrollActivate は 2 本指でなぞっている間、
/// scroll は前の更新からの変化量、gestureScroll は 2 本指を置いた位置からの距離（パッドの端から端までが 1）。
/// gestureScroll には OpenXR の Feature「Android XR Trackpad Gestures Interaction」が要る。
/// この Feature の値（gestureScroll・scrollActivate）は別のデバイス（Android XR Trackpad Gestures）に出ることがあるので、マウスに無ければそちらから取る。
/// Project Validation の「Experimental feature in use」の Fix はこれを OFF にするので押さないこと。
/// gestureScroll が 0 のままなら、Project Settings > XR Plug-in Management > OpenXR（Android）でこの Feature が ON か確かめる。
///
/// gestureScroll needs the OpenXR feature "Android XR Trackpad Gestures Interaction".
/// Its values (gestureScroll, scrollActivate) may come on a separate device (Android XR Trackpad Gestures); they are taken from there when the mouse lacks them.
/// The Project Validation fix for "Experimental feature in use" turns it off, so do not apply that fix.
/// If gestureScroll stays at 0, check that the feature is on in Project Settings > XR Plug-in Management > OpenXR (Android).
///
/// Finds the OpenXR mouse device (AndroidMouseInteraction) and reads the trackpad values from it.
/// The device appears only after the OS switches to mouse input, so it is searched for once a second.
/// click / secondaryClick / tertiaryClick are 1 / 2 / 3-finger taps, scrollActivate is on while two fingers slide,
/// scroll is the change since the last update, gestureScroll is the offset from where two fingers touched (pad edge to edge = 1).
/// </summary>
public class TrackpadMouse
{
    float nextSearch;

    public InputDevice Device { get; private set; }
    public ButtonControl Click { get; private set; }
    public ButtonControl SecondaryClick { get; private set; }
    public ButtonControl TertiaryClick { get; private set; }
    public ButtonControl ScrollActivate { get; private set; }
    public Vector2Control Scroll { get; private set; }
    public Vector2Control GestureScroll { get; private set; }

    /// <summary>OpenXR の Feature「Android XR Trackpad Gestures Interaction」が ON なら true（gestureScroll に要る）。</summary>
    public static bool GesturesEnabled =>
        OpenXRSettings.Instance != null && OpenXRSettings.Instance.GetFeatures<OpenXRFeature>()
            .Any(f => f.GetType().Name == "AndroidXRTrackpadGesturesInteraction" && f.enabled);

    /// <summary>マウスのデバイスがあれば true。無いか gestureScroll がまだ見つからなければ 1 秒おきに探す。</summary>
    public bool Refresh()
    {
        var found = Device != null && Device.added;
        if (found && GestureScroll != null && GestureScroll.device.added) return true;
        if (Time.unscaledTime < nextSearch) return found;
        nextSearch = Time.unscaledTime + 1f;
        Device = InputSystem.devices.FirstOrDefault(d => d.layout != null && d.layout.Contains("AndroidMouseInteraction"));
        if (Device == null) return false;
        Click = Device.TryGetChildControl<ButtonControl>("click");
        SecondaryClick = Device.TryGetChildControl<ButtonControl>("secondaryClick");
        TertiaryClick = Device.TryGetChildControl<ButtonControl>("tertiaryClick");
        Scroll = Device.TryGetChildControl<Vector2Control>("scroll");
        ScrollActivate = Find<ButtonControl>("scrollActivate");
        GestureScroll = Find<Vector2Control>("gestureScroll");
        return true;
    }

    /// <summary>マウスのデバイス、無ければ他のデバイス（Android XR Trackpad Gestures）から名前でコントロールを探す。</summary>
    T Find<T>(string name) where T : InputControl =>
        Device.TryGetChildControl<T>(name) ?? InputSystem.devices.Select(d => d.TryGetChildControl<T>(name)).FirstOrDefault(c => c != null);

    /// <summary>ボタンが押されていれば true（コントロールが無ければ false）。</summary>
    public static bool IsOn(ButtonControl button) => button != null && button.isPressed;

    /// <summary>この更新で押されたら true。</summary>
    public static bool WasPressed(ButtonControl button) => button != null && button.wasPressedThisFrame;

    /// <summary>2 軸の値（コントロールが無ければ 0）。</summary>
    public static Vector2 Read(Vector2Control control) => control != null ? control.ReadValue() : Vector2.zero;
}
