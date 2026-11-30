// Copyright (c) 2026 Takahiro Miyaura
// SPDX-License-Identifier: BSL-1.0
// Distributed under the Boost Software License, Version 1.0.
// See https://www.boost.org/LICENSE_1_0.txt

using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// テンプレートから作ったプロジェクトの初期化。パッケージ名（Android・Standalone・iOS）・製品名・会社名を設定する。
/// テンプレートのままだと全プロジェクトが同じパッケージ名になり、実機で上書きインストールされるので、作成直後に 1 回実行する。
/// 基本版では、手のゴーストに使う XR Hands の HandVisualizer サンプルも取り込む。
///
/// Initializes a project created from the template: sets the package name (Android, Standalone, iOS), product name and company name.
/// Run it once right after creating the project. In the base template it also imports the XR Hands HandVisualizer sample.
///
/// unity run &lt;project&gt; -- -buildTarget Android -executeMethod AndroidXRProjectInit.Run -appId com.example.myxrapp -productName MyXrApp [-companyName MyCompany]
/// </summary>
public static class AndroidXRProjectInit
{
    /// <summary>コマンドラインの -appId（必須）・-productName・-companyName を設定する（batchmode 用）。</summary>
    public static void Run()
    {
        var appId = GetArg("-appId");
        var productName = GetArg("-productName");
        var companyName = GetArg("-companyName");

        if (string.IsNullOrEmpty(appId))
        {
            Debug.LogError("[AndroidXRProjectInit] -appId が指定されていません（例: -appId com.example.myxrapp）");
            EditorApplication.Exit(1);
            return;
        }

        foreach (var target in new[] { NamedBuildTarget.Android, NamedBuildTarget.Standalone, NamedBuildTarget.iOS })
            PlayerSettings.SetApplicationIdentifier(target, appId);
        Debug.Log($"[AndroidXRProjectInit] Package Name -> {appId}");

        if (!string.IsNullOrEmpty(productName))
        {
            PlayerSettings.productName = productName;
            Debug.Log($"[AndroidXRProjectInit] Product Name -> {productName}");
        }

        if (!string.IsNullOrEmpty(companyName))
        {
            PlayerSettings.companyName = companyName;
            Debug.Log($"[AndroidXRProjectInit] Company Name -> {companyName}");
        }

        AndroidXRHandVisualizer.ImportIfNeeded();

        AssetDatabase.SaveAssets();
    }

    /// <summary>コマンドラインで name の次にある値を返す（無ければ null）。</summary>
    static string GetArg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        }
        return null;
    }
}
