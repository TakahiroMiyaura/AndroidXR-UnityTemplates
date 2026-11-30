// Copyright (c) 2026 Takahiro Miyaura
// SPDX-License-Identifier: BSL-1.0
// Distributed under the Boost Software License, Version 1.0.
// See https://www.boost.org/LICENSE_1_0.txt

using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.PackageManager.UI;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 手のゴースト表示に使う XR Hands の HandVisualizer サンプルを取り込み、マテリアルを URP のシェーダーに切り替える。
/// テンプレートにはサンプルを同梱していない。シーンは GUID で参照しているので、取り込むと自動でつながる。
/// メニュー Tools/Android XR/Import Hand Visualizer Sample。AndroidXRProjectInit.Run からも呼ばれる。
///
/// Imports the XR Hands "HandVisualizer" sample used for the hand visuals and switches its materials to URP shaders.
/// The templates do not ship the sample; the scenes reference its prefabs by GUID, so they reconnect after the import.
/// Menu: Tools > Android XR > Import Hand Visualizer Sample. AndroidXRProjectInit.Run also calls this.
/// </summary>
public static class AndroidXRHandVisualizer
{
    const string Package = "com.unity.xr.hands";
    const string SampleName = "HandVisualizer";

    [MenuItem("Tools/Android XR/Import Hand Visualizer Sample")]
    static void ImportFromMenu() => Import(force: true);

    /// <summary>基本版のシーン（手のゴーストを使う）があるときだけ取り込む。</summary>
    public static void ImportIfNeeded()
    {
        if (AssetDatabase.LoadMainAssetAtPath("Assets/Scenes/VR_SampleScene.unity") == null) return;
        Import(force: false);
    }

    /// <summary>サンプルを取り込み（取り込み済みなら force のときだけ）、シェーダーを切り替える。</summary>
    static void Import(bool force)
    {
        var sample = Sample.FindByPackage(Package, null).FirstOrDefault(s => s.displayName == SampleName);
        if (string.IsNullOrEmpty(sample.displayName))
        {
            Debug.LogWarning($"[AndroidXRHandVisualizer] {Package} の {SampleName} サンプルが見つかりません");
            return;
        }
        if (!sample.isImported || force)
        {
            sample.Import(Sample.ImportOptions.HideImportWindow | Sample.ImportOptions.OverridePreviousImports);
            AssetDatabase.Refresh();
            Debug.Log($"[AndroidXRHandVisualizer] Imported: {sample.importPath}");
        }
        ApplyPipelineShaders(sample.importPath);
    }

    /// <summary>サンプルの MaterialPipelineHandler.asset にある「マテリアル → URP のシェーダー名」に従って切り替え、保存する。</summary>
    static void ApplyPipelineShaders(string importPath)
    {
        if (GraphicsSettings.currentRenderPipeline == null) return;
        var handler = Directory.GetFiles(importPath, "MaterialPipelineHandler.asset", SearchOption.AllDirectories).FirstOrDefault();
        if (handler == null) return;
        var rel = Path.GetRelativePath(Path.GetDirectoryName(Application.dataPath), importPath).Replace('\\', '/');

        var pattern = new Regex(@"material: \{fileID: \d+, guid: (\w+), type: \d\}\s+useSRPShaderName: \d\s+scriptableRenderPipelineShaderName: (.+)");
        foreach (Match m in pattern.Matches(File.ReadAllText(handler)))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(m.Groups[1].Value));
            var shader = Shader.Find(m.Groups[2].Value.Trim());
            if (material == null || shader == null || material.shader == shader) continue;
            var color = material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
            material.shader = shader;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            Debug.Log($"[AndroidXRHandVisualizer] {material.name} -> {shader.name} ({rel})");
        }
    }
}
