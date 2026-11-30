// Copyright (c) 2026 Takahiro Miyaura
// SPDX-License-Identifier: BSL-1.0
// Distributed under the Boost Software License, Version 1.0.
// See https://www.boost.org/LICENSE_1_0.txt

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using UnityEditor.Android;
using UnityEngine;

/// <summary>
/// 生成された Gradle プロジェクトの AndroidManifest から、android:name が同じ uses-permission / uses-feature / uses-native-library を 1 つに畳む。
/// androidxr-openxr と Android XR Extensions を同居させると uses-feature android.software.xr.api.spatial が版違いで 2 行になり、
/// マニフェストのマージが失敗するため。version が食い違うときは高い方を残す。各パッケージの後処理より後に走る。
///
/// Merges duplicate uses-permission / uses-feature / uses-native-library entries (same android:name) in the generated manifests.
/// Without it, androidxr-openxr and Android XR Extensions both add android.software.xr.api.spatial and the manifest merge fails.
/// When versions differ, the higher one is kept. Runs after the packages' own build hooks.
/// </summary>
public class ManifestDedupe : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 9999;

    static readonly string[] DedupeElements = { "uses-permission", "uses-feature", "uses-native-library" };

    const string AndroidNs = "http://schemas.android.com/apk/res/android";

    /// <summary>unityLibrary の 2 つの AndroidManifest.xml を畳む。</summary>
    public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
    {
        var targets = new[]
        {
            Path.Combine(unityLibraryPath, "src", "main", "AndroidManifest.xml"),
            Path.Combine(unityLibraryPath, "xrmanifest.androidlib", "AndroidManifest.xml"),
        };

        foreach (var t in targets)
        {
            try { Dedupe(t); }
            catch (Exception e) { Debug.LogError($"[ManifestDedupe] {t}: {e.GetType().Name}: {e.Message}"); }
        }
    }

    /// <summary>1 つの AndroidManifest.xml から重複を取り除き、変わったら保存する。</summary>
    static void Dedupe(string path)
    {
        if (!File.Exists(path))
        {
            Debug.Log($"[ManifestDedupe] skip (無い): {path}");
            return;
        }

        var doc = new XmlDocument();
        doc.Load(path);
        var root = doc.DocumentElement;

        var removed = 0;
        foreach (var elementName in DedupeElements)
        {
            foreach (var parent in Parents(root))
            {
                var byName = new Dictionary<string, XmlElement>(StringComparer.Ordinal);
                foreach (var el in parent.ChildNodes.OfType<XmlElement>().Where(e => e.Name == elementName).ToList())
                {
                    var name = el.GetAttribute("name", AndroidNs);
                    if (string.IsNullOrEmpty(name)) continue;

                    if (!byName.TryGetValue(name, out var kept))
                    {
                        byName[name] = el;
                        continue;
                    }

                    var keptV = ParseVersion(kept.GetAttribute("version", AndroidNs));
                    var thisV = ParseVersion(el.GetAttribute("version", AndroidNs));
                    if (thisV > keptV)
                    {
                        parent.RemoveChild(kept);
                        byName[name] = el;
                    }
                    else
                    {
                        parent.RemoveChild(el);
                    }
                    Debug.Log(thisV == keptV
                        ? $"[ManifestDedupe] {elementName} '{name}': 完全重複を 1 つ削除"
                        : $"[ManifestDedupe] {elementName} '{name}': version {Math.Min(keptV, thisV)} を捨てて {Math.Max(keptV, thisV)} を採用");
                    removed++;
                }
            }
        }

        if (removed > 0)
        {
            doc.Save(path);
            Debug.Log($"[ManifestDedupe] {removed} 要素を削除: {path}");
        }
        else
        {
            Debug.Log($"[ManifestDedupe] 重複なし: {path}");
        }
    }

    /// <summary>重複を探す親要素（manifest と application）を返す。</summary>
    static IEnumerable<XmlElement> Parents(XmlElement root)
    {
        yield return root;
        foreach (var app in root.ChildNodes.OfType<XmlElement>().Where(e => e.Name == "application"))
            yield return app;
    }

    /// <summary>android:version を 10 進（"3"）または 16 進（"0x00010001"）として読む。読めなければ -1。</summary>
    static long ParseVersion(string s)
    {
        if (string.IsNullOrEmpty(s)) return -1;
        s = s.Trim();
        var hex = s.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        return long.TryParse(hex ? s.Substring(2) : s, hex ? NumberStyles.AllowHexSpecifier : NumberStyles.Integer,
            CultureInfo.InvariantCulture, out var v) ? v : -1;
    }
}
