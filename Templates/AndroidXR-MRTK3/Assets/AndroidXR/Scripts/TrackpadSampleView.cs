// Copyright (c) 2026 Takahiro Miyaura
// SPDX-License-Identifier: BSL-1.0
// Distributed under the Boost Software License, Version 1.0.
// See https://www.boost.org/LICENSE_1_0.txt

using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// パックのトラックパッドの値を数値と 2 軸の図で見せるパネル。RAW: ON / OFF で取り方を切り替えて比べる。
/// RAW: OFF は OpenXR のマウス（TrackpadMouse）。タップ・scrollActivate の 0 / 1 と回数、scroll と gestureScroll、
/// 図は ±1 の四角に gestureScroll（橙）と scroll（青）の点。
/// gestureScroll には OpenXR の Feature「Android XR Trackpad Gestures Interaction」が要る（OFF ならパネルに赤字で出す）。
/// Project Validation の「Experimental feature in use」の Fix はこれを OFF にするので押さないこと。
/// RAW: ON は Android の Pointer Capture（TrackpadCapture）。指の本数、1 本目の指の座標と「置いた位置からの距離 ÷ パッドの大きさ」、
/// 図はパッドの形と指ごとの点。キャプチャ中は OpenXR のマウスと OS のカーソル・ランチャーが止まる。
///
/// Panel that shows the puck trackpad values as numbers and a 2-axis figure, switching between two sources.
/// RAW: OFF reads the OpenXR mouse (TrackpadMouse): tap / scrollActivate states and counts, scroll and gestureScroll,
/// with gestureScroll (orange) and scroll (blue) dots in a ±1 square.
/// gestureScroll needs the OpenXR feature "Android XR Trackpad Gestures Interaction" (the panel shows a red note when it is off).
/// The Project Validation fix for "Experimental feature in use" turns it off, so do not apply that fix.
/// RAW: ON reads Android pointer capture (TrackpadCapture): finger count, the first finger's position and its travel
/// divided by the pad size, with a dot per finger on a pad outline. While captured, the OpenXR mouse and the system cursor stop.
/// </summary>
public class TrackpadSampleView : MonoBehaviour
{
    [SerializeField] Vector3 panelPosition = new Vector3(0f, 1.64f, 1.2f);
    [SerializeField] float panelYaw;
    [SerializeField] float panelScale = 0.0005f;
    [Tooltip("RAW の切り替えボタン。ラベルをこの上に出す / The RAW toggle button; its label is placed above it")]
    [SerializeField] Transform rawButton;
    [Tooltip("パッドの座標の範囲 / Pad coordinate range (AURA puck: 1440 x 2880)")]
    [SerializeField] Vector2 padSize = new Vector2(1440f, 2880f);

    const float Half = 150f;
    static readonly string[] MouseLabels = { "click\n(1 finger tap)", "secondaryClick\n(2 finger tap)", "tertiaryClick\n(3 finger tap)", "scrollActivate\n(2 finger slide)" };
    static readonly string[] RawLabels = { "1 finger\non the pad", "2 fingers\non the pad", "3 fingers\non the pad", "capture\nheld" };
    static readonly Color[] FingerColors = { TrackpadUI.Accent, TrackpadUI.Blue, new Color(1f, 0.45f, 0.75f), new Color(0.5f, 1f, 0.5f) };

    readonly TrackpadMouse mouse = new TrackpadMouse();
    readonly int[] counts = new int[4];
    Vector2 slideMin, slideMax;

    readonly TrackpadCapture.Finger[] fingers = new TrackpadCapture.Finger[TrackpadCapture.MaxFingers];
    int anchorId = -1;
    Vector2 anchorPos;
    int rateEvents, rate;
    float rateTimer, nextCheck;
    bool raw, gestures;

    Text modeText, statusText, buttonLabel, footText, rowTitle1, rowTitle2, row1x, row1y, row2x, row2y;
    readonly Image[] cells = new Image[4];
    readonly Text[] cellLabels = new Text[4], cellValues = new Text[4];
    RectTransform squareGroup, padGroup, padRect;
    Image scrollDot, gestureDot;
    Image[] fingerDots;

    void Start()
    {
        gestures = TrackpadMouse.GesturesEnabled;
        if (!gestures) Debug.LogWarning("[TrackpadSampleView] OpenXR feature \"Android XR Trackpad Gestures Interaction\" is off, so gestureScroll stays 0. " +
            "Turn it on in Project Settings > XR Plug-in Management > OpenXR (Android). The Project Validation fix for \"Experimental feature in use\" turns it off.");
        Build();
        SetRaw(false);
    }

    void OnDisable() => TrackpadCapture.Stop();

    /// <summary>RAW の ON / OFF を切り替える。ボタンの Select Entered から呼ぶ。</summary>
    public void ToggleRaw() => SetRaw(!raw);

    void SetRaw(bool on)
    {
        raw = on;
        anchorId = -1;
        if (on) TrackpadCapture.Start(); else TrackpadCapture.Stop();
        TrackpadCapture.Read(fingers, out rateEvents);
        squareGroup.gameObject.SetActive(!on);
        padGroup.gameObject.SetActive(on);
        for (var i = 0; i < 4; i++) cellLabels[i].text = on ? RawLabels[i] : MouseLabels[i];
        modeText.text = on ? "<b>RAW: ON</b>  Android pointer capture" : "<b>RAW: OFF</b>  OpenXR mouse";
        rowTitle1.text = on ? "<b>finger 1</b>\n<size=18>position on the pad\n(0..1440 x 0..2880)</size>"
                            : "<b>scroll</b>\n<size=18>change since last update\n(about 18 times/s, about ±1 max)</size>";
        rowTitle2.text = on ? "<b>finger 1 travel</b>\n<size=18>from where it touched ÷ pad size\n(same scale as gestureScroll)</size>"
                            : "<b>gestureScroll</b>\n<size=18>distance from where 2 fingers\ntouched (pad edge to edge = 1)</size>";
        footText.text = on ? "System cursor and launcher gestures are paused while RAW is on." : "";
        if (buttonLabel != null) buttonLabel.text = (on ? "RAW: ON" : "RAW: OFF") + "\n<size=20>press to switch</size>";
    }

    void Update()
    {
        if (raw) UpdateRaw(); else UpdateMouse();
    }

    void UpdateMouse()
    {
        if (!mouse.Refresh()) { statusText.text = "Waiting for AndroidMouseInteraction... (tap the pad once)"; return; }
        statusText.text = mouse.Device.layout;

        var buttons = new[] { mouse.Click, mouse.SecondaryClick, mouse.TertiaryClick, mouse.ScrollActivate };
        for (var i = 0; i < 4; i++)
        {
            if (TrackpadMouse.WasPressed(buttons[i])) counts[i]++;
            Cell(i, TrackpadMouse.IsOn(buttons[i]), "count " + counts[i]);
        }

        var s = TrackpadMouse.Read(mouse.Scroll);
        var g = TrackpadMouse.Read(mouse.GestureScroll);
        if (TrackpadMouse.WasPressed(mouse.ScrollActivate)) slideMin = slideMax = g;
        if (TrackpadMouse.IsOn(mouse.ScrollActivate)) { slideMin = Vector2.Min(slideMin, g); slideMax = Vector2.Max(slideMax, g); }

        ShowRows(TrackpadUI.Num(s.x), TrackpadUI.Num(s.y), TrackpadUI.Num(g.x), TrackpadUI.Num(g.y));
        footText.text = gestures
            ? $"this 2-finger slide:  x {TrackpadUI.Num(slideMin.x)}..{TrackpadUI.Num(slideMax.x)}   y {TrackpadUI.Num(slideMin.y)}..{TrackpadUI.Num(slideMax.y)}"
            : "<color=#FF6666>gestureScroll is off: turn on the OpenXR feature \"Android XR Trackpad Gestures Interaction\"\n" +
              "(the Project Validation fix for \"Experimental feature in use\" turns it off)</color>";
        scrollDot.rectTransform.anchoredPosition = Clamp1(s) * Half;
        gestureDot.rectTransform.anchoredPosition = Clamp1(g) * Half;
    }

    void UpdateRaw()
    {
        if (Time.unscaledTime >= nextCheck)
        {
            nextCheck = Time.unscaledTime + 1f;
            TrackpadCapture.CheckCaptured();
        }
        var count = TrackpadCapture.Read(fingers, out var events);
        rateTimer += Time.unscaledDeltaTime;
        if (rateTimer >= 1f) { rate = Mathf.RoundToInt((events - rateEvents) / rateTimer); rateEvents = events; rateTimer = 0f; }
        statusText.text = $"updates/s {rate}    {(TrackpadCapture.Captured ? "capture held" : "capture not held yet (about 1 s)")}";

        for (var i = 0; i < 3; i++) Cell(i, count == i + 1, "");
        Cell(3, TrackpadCapture.Captured, "");

        var anchor = System.Array.FindIndex(fingers, 0, count, f => f.Id == anchorId);
        if (anchor < 0 && count > 0)
        {
            anchor = 0;
            anchorId = fingers[0].Id;
            anchorPos = new Vector2(fingers[0].X, fingers[0].Y);
        }
        if (anchor < 0) ShowRows("-", "-", "-", "-");
        else
        {
            var f = fingers[anchor];
            var travel = new Vector2((f.X - anchorPos.x) / padSize.x, (anchorPos.y - f.Y) / padSize.y);
            ShowRows(f.X.ToString("F0"), f.Y.ToString("F0"), TrackpadUI.Num(travel.x), TrackpadUI.Num(travel.y));
        }

        for (var i = 0; i < fingerDots.Length; i++)
        {
            fingerDots[i].enabled = i < count;
            if (i >= count) continue;
            var p = new Vector2(fingers[i].X / padSize.x - 0.5f, 0.5f - fingers[i].Y / padSize.y);
            fingerDots[i].rectTransform.anchoredPosition = Vector2.Scale(p, padRect.sizeDelta);
            fingerDots[i].color = FingerColors[i % FingerColors.Length];
        }
    }

    void ShowRows(string x1, string y1, string x2, string y2)
    {
        row1x.text = x1; row1y.text = y1;
        row2x.text = x2; row2y.text = y2;
    }

    void Cell(int i, bool on, string sub)
    {
        cells[i].color = on ? TrackpadUI.Accent : TrackpadUI.Off;
        cellLabels[i].color = cellValues[i].color = on ? Color.black : Color.white;
        cellValues[i].text = $"<size=56><b>{(on ? 1 : 0)}</b></size>" + (sub.Length > 0 ? $"\n<size=18>{sub}</size>" : "");
    }

    static Vector2 Clamp1(Vector2 v) => new Vector2(Mathf.Clamp(v.x, -1f, 1f), Mathf.Clamp(v.y, -1f, 1f));

    void Build()
    {
        var rt = TrackpadUI.Panel("Trackpad Sample Panel", new Vector2(1500f, 900f), panelPosition, panelYaw, panelScale);
        modeText = TrackpadUI.Label(rt, new Vector2(0f, 405f), new Vector2(1460f, 50f), 32);
        statusText = TrackpadUI.Label(rt, new Vector2(0f, 365f), new Vector2(1460f, 26f), 18);

        const float left = -230f;
        for (var i = 0; i < 4; i++)
        {
            var pos = new Vector2(left - 405f + i * 270f, 250f);
            cells[i] = TrackpadUI.Box(rt, pos, new Vector2(255f, 170f), TrackpadUI.Off);
            cellLabels[i] = TrackpadUI.Label(rt, pos + new Vector2(0f, 52f), new Vector2(250f, 56f), 18);
            cellValues[i] = TrackpadUI.Label(rt, pos + new Vector2(0f, -25f), new Vector2(250f, 100f), 20);
        }
        TrackpadUI.Label(rt, new Vector2(left + 20f, 130f), new Vector2(200f, 36f), 26, "<b>x</b>");
        TrackpadUI.Label(rt, new Vector2(left + 330f, 130f), new Vector2(200f, 36f), 26, "<b>y</b>");
        Row(rt, left, 20f, out rowTitle1, out row1x, out row1y);
        Row(rt, left, -170f, out rowTitle2, out row2x, out row2y);
        footText = TrackpadUI.Label(rt, new Vector2(left, -300f), new Vector2(1060f, 30f), 20);

        var figure = new Vector2(530f, 0f);
        var line = new Color(0.3f, 0.35f, 0.45f);
        squareGroup = TrackpadUI.Group(rt, "Square", figure);
        TrackpadUI.Label(squareGroup, new Vector2(0f, 200f), new Vector2(400f, 30f), 20, "<color=#FFB333>● gestureScroll</color>   <color=#59BFFF>● scroll</color>");
        TrackpadUI.Box(squareGroup, Vector2.zero, new Vector2(2f * Half, 2f * Half), TrackpadUI.Well);
        TrackpadUI.Box(squareGroup, Vector2.zero, new Vector2(2f * Half, 2f), line);
        TrackpadUI.Box(squareGroup, Vector2.zero, new Vector2(2f, 2f * Half), line);
        TrackpadUI.Label(squareGroup, new Vector2(0f, Half + 16f), new Vector2(80f, 24f), 16, "y +1");
        TrackpadUI.Label(squareGroup, new Vector2(Half + 35f, 0f), new Vector2(80f, 24f), 16, "x +1");
        scrollDot = TrackpadUI.Dot(squareGroup, 26f, TrackpadUI.Blue);
        gestureDot = TrackpadUI.Dot(squareGroup, 34f, TrackpadUI.Accent);

        padGroup = TrackpadUI.Group(rt, "Pad", figure);
        TrackpadUI.Label(padGroup, new Vector2(0f, 200f), new Vector2(400f, 30f), 20, "pad (fingers)");
        var frame = TrackpadUI.Box(padGroup, Vector2.zero, new Vector2(186f, 366f), new Color(0.6f, 0.7f, 0.8f));
        padRect = TrackpadUI.Box(frame.rectTransform, Vector2.zero, new Vector2(178f, 358f), new Color(0.12f, 0.15f, 0.2f)).rectTransform;
        TrackpadUI.Label(padRect, new Vector2(0f, 160f), new Vector2(170f, 26f), 16, "top").color = new Color(0.6f, 0.65f, 0.7f);
        fingerDots = new Image[TrackpadCapture.MaxFingers];
        for (var i = 0; i < fingerDots.Length; i++)
        {
            fingerDots[i] = TrackpadUI.Dot(padRect, 30f, Color.white);
            fingerDots[i].enabled = false;
        }

        if (rawButton == null) return;
        var label = TrackpadUI.Panel("RAW Button Label", new Vector2(200f, 70f), Vector3.zero, 0f, 0.001f);
        label.SetParent(rawButton, false);
        label.localPosition = new Vector3(0f, 0.12f, 0f);
        buttonLabel = TrackpadUI.Label(label, Vector2.zero, label.sizeDelta, 30);
    }

    static void Row(RectTransform parent, float cx, float y, out Text title, out Text xText, out Text yText)
    {
        TrackpadUI.Box(parent, new Vector2(cx, y), new Vector2(1060f, 170f), TrackpadUI.Well);
        title = TrackpadUI.Label(parent, new Vector2(cx - 340f, y), new Vector2(380f, 160f), 26);
        xText = TrackpadUI.Label(parent, new Vector2(cx + 20f, y), new Vector2(300f, 160f), 80);
        yText = TrackpadUI.Label(parent, new Vector2(cx + 330f, y), new Vector2(300f, 160f), 80);
    }
}
