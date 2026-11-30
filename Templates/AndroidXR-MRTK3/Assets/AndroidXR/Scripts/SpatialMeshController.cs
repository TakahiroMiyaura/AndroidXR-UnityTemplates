// Copyright (c) 2026 Takahiro Miyaura
// SPDX-License-Identifier: BSL-1.0
// Distributed under the Boost Software License, Version 1.0.
// See https://www.boost.org/LICENSE_1_0.txt

using System.Collections.Generic;
using Google.XR.Extensions;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Android XR Extensions の Scene Meshing で、現実の床・壁・家具のメッシュを作る。
/// 各メッシュは meshPrefab（奥行きだけ書くマテリアル + MeshCollider）で置くので、現実の物の後ろの仮想物が隠れ、仮想物は現実の面に当たる。
/// XR Origin の Camera Offset の子に置き、SCENE_UNDERSTANDING_FINE が許可されてから有効にする（EnableAfterPermission）。
/// メッシュは maxMeshesPerBatch 個ずつ batchInterval 秒おきに作り、原点が変わったら（中央に再配置）すべて作り直す。
///
/// Builds real-world meshes (floor, walls, furniture) with Android XR Extensions scene meshing.
/// Each mesh uses meshPrefab (depth-only material + MeshCollider), so real surfaces hide and stop virtual objects.
/// Put this under the XR Origin's Camera Offset and enable it after SCENE_UNDERSTANDING_FINE is granted.
/// Meshes are generated a few at a time, and all of them are regenerated when the tracking origin changes.
/// </summary>
public class SpatialMeshController : MonoBehaviour
{
    [SerializeField] MeshFilter meshPrefab;
    [Tooltip("一度に作るメッシュの最大数 / Max meshes generated per batch")]
    [SerializeField] int maxMeshesPerBatch = 16;
    [Tooltip("ひとまとまり作り終えてから次を作るまでの秒数 / Seconds to wait between batches")]
    [SerializeField] float batchInterval = 0.25f;
    [Tooltip("メッシュを見えるようにする（空間認識の確認用）。OFF なら見えないまま奥行きだけ書く / Show the mesh for debugging")]
    [SerializeField] bool showMesh;
    [SerializeField] Material visibleMaterial;

    readonly Dictionary<MeshId, MeshFilter> meshes = new Dictionary<MeshId, MeshFilter>();
    readonly List<MeshInfo> meshInfos = new List<MeshInfo>();
    readonly List<MeshId> pending = new List<MeshId>();
    readonly HashSet<MeshId> pendingSet = new HashSet<MeshId>();
    readonly List<XRInputSubsystem> inputSubsystems = new List<XRInputSubsystem>();
    XRMeshSubsystem subsystem;
    int generating;
    float nextBatchTime;

    /// <summary>置いてあるメッシュの数。</summary>
    public int MeshCount => meshes.Count;

    /// <summary>作る（作り直す）のを待っているメッシュの数。</summary>
    public int PendingCount => pending.Count;

    void OnEnable()
    {
        var list = new List<XRMeshSubsystem>();
        SubsystemManager.GetSubsystems(list);
        subsystem = list.Count > 0 ? list[0] : null;
        if (subsystem == null)
            Debug.LogWarning("[SpatialMeshController] No XRMeshSubsystem. Enable 'Android XR (Extensions): Scene Meshing' in the OpenXR settings.");

        SubsystemManager.GetSubsystems(inputSubsystems);
        foreach (var input in inputSubsystems) input.trackingOriginUpdated += OnTrackingOriginUpdated;
    }

    void OnDisable()
    {
        foreach (var input in inputSubsystems) input.trackingOriginUpdated -= OnTrackingOriginUpdated;
        inputSubsystems.Clear();
    }

    /// <summary>原点が変わったら、置いてあるメッシュをすべて作り直す。</summary>
    void OnTrackingOriginUpdated(XRInputSubsystem input)
    {
        foreach (var id in meshes.Keys) Enqueue(id);
        Debug.Log($"[SpatialMeshController] Tracking origin updated. Regenerating {pending.Count} meshes");
    }

    void Update()
    {
        if (subsystem == null || !subsystem.running || meshPrefab == null) return;

        CollectChanges();

        if (generating > 0 || Time.time < nextBatchTime || pending.Count == 0) return;
        var count = Mathf.Min(maxMeshesPerBatch, pending.Count);
        for (var i = 0; i < count; i++)
        {
            pendingSet.Remove(pending[i]);
            Generate(pending[i]);
        }
        pending.RemoveRange(0, count);
    }

    /// <summary>作り直しの待ち行列に加える（すでにあれば何もしない）。</summary>
    void Enqueue(MeshId id)
    {
        if (pendingSet.Add(id)) pending.Add(id);
    }

    /// <summary>空間メッシュの差分を受け取り、追加・更新は待ち行列へ、削除はすぐ消す。</summary>
    void CollectChanges()
    {
        if (!subsystem.TryGetMeshInfos(meshInfos)) return;
        foreach (var info in meshInfos)
        {
            if (!subsystem.IsSceneMeshId(info.MeshId)) continue;

            switch (info.ChangeState)
            {
                case MeshChangeState.Added:
                case MeshChangeState.Updated:
                    Enqueue(info.MeshId);
                    break;
                case MeshChangeState.Removed:
                    if (pendingSet.Remove(info.MeshId)) pending.Remove(info.MeshId);
                    if (meshes.TryGetValue(info.MeshId, out var removed))
                    {
                        Destroy(removed.gameObject);
                        meshes.Remove(info.MeshId);
                    }
                    break;
            }
        }
    }

    /// <summary>メッシュを（無ければプレハブから置いて）非同期で作る。</summary>
    void Generate(MeshId id)
    {
        if (!meshes.TryGetValue(id, out var filter))
        {
            filter = Instantiate(meshPrefab, transform);
            filter.name = "SpatialMesh " + id;
            filter.sharedMesh = new Mesh();
            if (showMesh && visibleMaterial != null) filter.GetComponent<MeshRenderer>().sharedMaterial = visibleMaterial;
            meshes.Add(id, filter);
        }
        generating++;
        subsystem.GenerateMeshAsync(id, filter.sharedMesh, null, MeshVertexAttributes.Normals,
            OnMeshGenerated, MeshGenerationOptions.ConsumeTransform);
    }

    /// <summary>生成結果の位置・向き・大きさを Transform に反映し、コライダーを作り直す。</summary>
    void OnMeshGenerated(MeshGenerationResult result)
    {
        generating--;
        if (generating == 0) nextBatchTime = Time.time + batchInterval;
        if (result.Status != MeshGenerationStatus.Success) return;
        if (!meshes.TryGetValue(result.MeshId, out var filter)) return;
        filter.transform.localPosition = result.Position;
        filter.transform.localRotation = result.Rotation;
        filter.transform.localScale = result.Scale;
        var collider = filter.GetComponent<MeshCollider>();
        if (collider != null)
        {
            collider.sharedMesh = null;
            collider.sharedMesh = filter.sharedMesh;
        }
    }
}
