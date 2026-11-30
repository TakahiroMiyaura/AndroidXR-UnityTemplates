// Copyright (c) 2026 Takahiro Miyaura
// SPDX-License-Identifier: BSL-1.0
// Distributed under the Boost Software License, Version 1.0.
// See https://www.boost.org/LICENSE_1_0.txt

using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

/// <summary>
/// Android の Pointer Capture で、トラックパッド（AURA のパックなど）の指ごとの絶対座標を受け取る。権限も manifest の変更も要らない。
/// Start でキャプチャを始め、Read で今触れている指を読み、Stop で解く。キャプチャ中は OS のカーソルとランチャーのジェスチャが止まる。
/// アプリが前面でなくなると Android がキャプチャを解くので、Wanted のあいだは CheckCaptured を 1 秒に 1 回呼ぶ。
/// パッドの無い端末ではイベントが来ないだけ。Editor では何もしない。
///
/// Reads the absolute position of each finger on a touchpad (e.g. the AURA puck) through Android pointer capture.
/// No permission or manifest change is needed. Start begins capture, Read returns the touching fingers, Stop releases it.
/// While captured, the system cursor and launcher gestures stop. Android drops capture when the app loses focus,
/// so call CheckCaptured about once a second while Wanted. Does nothing in the Editor.
/// </summary>
public static class TrackpadCapture
{
    /// <summary>パッドに触れている 1 本の指（Id は MotionEvent のポインター ID、X / Y はパッドの座標）。</summary>
    public struct Finger
    {
        public int Id;
        public float X;
        public float Y;
    }

    public const int MaxFingers = 10;

    const int ActionUp = 1, ActionCancel = 3, ActionPointerUp = 6;

    static readonly object gate = new object();
    static readonly Finger[] fingers = new Finger[MaxFingers];
    static int fingerCount;
    static int eventCount;
    static bool captured;
    static bool wanted;

#if UNITY_ANDROID && !UNITY_EDITOR
    static Listener listener;
    static AndroidJavaObject view;

    /// <summary>View.OnCapturedPointerListener の実装。Android の UI スレッドで呼ばれる。</summary>
    class Listener : AndroidJavaProxy
    {
        readonly Finger[] scratch = new Finger[MaxFingers];

        public Listener() : base("android.view.View$OnCapturedPointerListener") { }

        /// <summary>MotionEvent から触れている指を取り出し、lock して共有の配列へ写す。</summary>
        public bool onCapturedPointer(AndroidJavaObject v, AndroidJavaObject e)
        {
            try
            {
                var action = e.Call<int>("getActionMasked");
                var allUp = action == ActionUp || action == ActionCancel;
                var count = allUp ? 0 : e.Call<int>("getPointerCount");
                var lifted = action == ActionPointerUp ? e.Call<int>("getActionIndex") : -1;
                var n = 0;
                for (var i = 0; i < count && n < MaxFingers; i++)
                {
                    if (i == lifted) continue;
                    scratch[n].Id = e.Call<int>("getPointerId", i);
                    scratch[n].X = e.Call<float>("getX", i);
                    scratch[n].Y = e.Call<float>("getY", i);
                    n++;
                }
                lock (gate)
                {
                    System.Array.Copy(scratch, fingers, n);
                    fingerCount = n;
                    eventCount++;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[TrackpadCapture] event failed: " + ex.Message);
            }
            finally
            {
                e?.Dispose();
                v?.Dispose();
            }
            return true;
        }
    }
#endif

    /// <summary>Start から Stop までのあいだ true。</summary>
    public static bool Wanted => wanted;

    /// <summary>最後に確かめたとき、キャプチャを持っていたか。</summary>
    public static bool Captured { get { lock (gate) return captured; } }

    /// <summary>今パッドに触れている指を into に写し、その本数を返す。events は受け取ったイベントの累計。</summary>
    public static int Read(Finger[] into, out int events)
    {
        lock (gate)
        {
            var n = Mathf.Min(fingerCount, into.Length);
            System.Array.Copy(fingers, into, n);
            events = eventCount;
            return n;
        }
    }

    /// <summary>フォーカスのある View でキャプチャを求める。</summary>
    public static void Start()
    {
        if (wanted) return;
        wanted = true;
        lock (gate) fingerCount = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidApplication.InvokeOnUIThread(() =>
        {
            try
            {
                using var window = AndroidApplication.currentActivity.Call<AndroidJavaObject>("getWindow");
                view?.Dispose();
                view = window.Call<AndroidJavaObject>("getCurrentFocus") ?? window.Call<AndroidJavaObject>("getDecorView");
                listener ??= new Listener();
                view.Call("setOnCapturedPointerListener", listener);
                view.Call("requestPointerCapture");
                Debug.Log("[TrackpadCapture] requested");
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[TrackpadCapture] request failed: " + ex.Message);
            }
        });
#endif
    }

    /// <summary>キャプチャを解き、OS の操作を戻す。</summary>
    public static void Stop()
    {
        if (!wanted) return;
        wanted = false;
        lock (gate)
        {
            fingerCount = 0;
            captured = false;
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidApplication.InvokeOnUIThread(() =>
        {
            try
            {
                view?.Call("releasePointerCapture");
                Debug.Log("[TrackpadCapture] released");
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[TrackpadCapture] release failed: " + ex.Message);
            }
        });
#endif
    }

    /// <summary>キャプチャを持っているかを確かめ（結果は少し後に Captured に入る）、外れていれば取り直す。</summary>
    public static void CheckCaptured()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!wanted || view == null) return;
        AndroidApplication.InvokeOnUIThread(() =>
        {
            try
            {
                if (!wanted) return;
                var has = view.Call<bool>("hasPointerCapture");
                lock (gate)
                {
                    if (has != captured) Debug.Log("[TrackpadCapture] held=" + has);
                    captured = has;
                    if (!has) fingerCount = 0;
                }
                if (!has) view.Call("requestPointerCapture");
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[TrackpadCapture] check failed: " + ex.Message);
            }
        });
#endif
    }
}
