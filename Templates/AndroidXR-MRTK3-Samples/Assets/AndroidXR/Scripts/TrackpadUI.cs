// Copyright (c) 2026 Takahiro Miyaura
// SPDX-License-Identifier: BSL-1.0
// Distributed under the Boost Software License, Version 1.0.
// See https://www.boost.org/LICENSE_1_0.txt

using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// トラックパッドのサンプルのパネルを実行時に組む uGUI の部品（World Space の Canvas、四角、文字、丸）。
/// 文字は Unity 組み込みのフォント（LegacyRuntime）なので、英数字だけを使う。
///
/// Small uGUI helpers that build the trackpad sample panels at runtime (world-space canvas, boxes, labels, dots).
/// Text uses Unity's built-in LegacyRuntime font, so only ASCII is used.
/// </summary>
public static class TrackpadUI
{
    public static readonly Color Background = new Color(0.05f, 0.07f, 0.12f, 0.9f);
    public static readonly Color Well = new Color(0.1f, 0.12f, 0.18f);
    public static readonly Color Off = new Color(0.14f, 0.16f, 0.22f);
    public static readonly Color Accent = new Color(0.95f, 0.7f, 0.2f);
    public static readonly Color Blue = new Color(0.35f, 0.75f, 1f);

    static Font font;
    static Sprite circle;

    /// <summary>World Space の Canvas を背景付きで作る。size はパネルの単位、scale は 1 単位の長さ（m）。</summary>
    public static RectTransform Panel(string name, Vector2 size, Vector3 position, float yaw, float scale)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one * scale;
        rt.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        Box(rt, Vector2.zero, size, Background);
        return rt;
    }

    /// <summary>空の RectTransform を作る（まとめて出し入れする部品の親）。</summary>
    public static RectTransform Group(RectTransform parent, string name, Vector2 position = default)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.anchoredPosition = position;
        return rt;
    }

    /// <summary>塗りの四角を作る。</summary>
    public static Image Box(RectTransform parent, Vector2 position, Vector2 size, Color color)
    {
        var img = new GameObject("Box", typeof(RectTransform)).AddComponent<Image>();
        img.rectTransform.SetParent(parent, false);
        img.rectTransform.anchoredPosition = position;
        img.rectTransform.sizeDelta = size;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>丸い点を作る。</summary>
    public static Image Dot(RectTransform parent, float size, Color color)
    {
        var img = Box(parent, Vector2.zero, new Vector2(size, size), color);
        img.sprite = Circle();
        return img;
    }

    /// <summary>リッチテキスト可の文字を作る。</summary>
    public static Text Label(RectTransform parent, Vector2 position, Vector2 size, int fontSize, string text = "",
        TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var t = new GameObject("Label", typeof(RectTransform)).AddComponent<Text>();
        t.rectTransform.SetParent(parent, false);
        t.rectTransform.anchoredPosition = position;
        t.rectTransform.sizeDelta = size;
        t.font = font;
        t.fontSize = fontSize;
        t.alignment = alignment;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.color = Color.white;
        t.raycastTarget = false;
        t.text = text;
        return t;
    }

    /// <summary>符号付きで小数 2 桁にする。</summary>
    public static string Num(float v) => v.ToString("+0.00;-0.00; 0.00");

    static Sprite Circle()
    {
        if (circle != null) return circle;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        var c = new Vector2(n / 2f, n / 2f);
        for (var i = 0; i < px.Length; i++)
        {
            var d = Vector2.Distance(new Vector2(i % n + 0.5f, i / n + 0.5f), c);
            px[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(n / 2f - d) * 255));
        }
        tex.SetPixels32(px);
        tex.Apply();
        return circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }
}
