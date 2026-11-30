// Copyright (c) 2026 Takahiro Miyaura
// SPDX-License-Identifier: BSL-1.0
// Distributed under the Boost Software License, Version 1.0.
// See https://www.boost.org/LICENSE_1_0.txt

using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

/// <summary>
/// 開いているシーンを「頭の動きに追従し、手でつかめる最小構成」にする。
/// Main Camera を XR Origin（Tracking Origin Mode = Device、頭の高さ 1.5 m）の下に移し、Tracked Pose Driver で HMD の姿勢を反映する。
/// 左右の手に XRI の Near-Far Interactor（つかむ・レイ）と Poke Interactor（押す）を付け、正面につかめるキューブを置く。
/// 手の入力は OpenXR の Hand Interaction Profile（&lt;HandInteraction&gt;）。すでに XR Origin があるシーンでは、手が無ければ手だけ足す。
///
/// Turns the open scene into a minimal head-tracked, hand-interactive setup: moves the Main Camera under an XR Origin
/// (Device tracking origin, 1.5 m head height) with a Tracked Pose Driver, adds XRI Near-Far and Poke interactors to both hands
/// (OpenXR Hand Interaction Profile) and a grabbable cube in front. If the scene already has an XR Origin, only the hands are added.
///
/// メニュー Tools/Android XR/Scene Setup・Tools/Android XR/Add Hand Interaction、または batchmode:
/// unity run &lt;project&gt; -- -buildTarget Android -executeMethod AndroidXRSceneSetup.Run
/// </summary>
public static class AndroidXRSceneSetup
{
    const string ScenePath = "Assets/Scenes/VR_SampleScene.unity";
    const string LineMaterialPath = "Assets/AndroidXR/Materials/HandRay.mat";

    /// <summary>開いているシーンを設定する。</summary>
    [MenuItem("Tools/Android XR/Scene Setup")]
    public static void SetupOpenScene() => Setup(EditorSceneManager.GetActiveScene());

    /// <summary>開いているシーンの XR Origin に手の Interactor だけを足す。</summary>
    [MenuItem("Tools/Android XR/Add Hand Interaction")]
    public static void AddHandInteractionToOpenScene()
    {
        var origin = Object.FindFirstObjectByType<XROrigin>();
        if (origin == null)
        {
            Debug.LogWarning("[AndroidXRSceneSetup] XR Origin がありません。先に Tools/Android XR/Scene Setup を実行してください");
            return;
        }
        if (AddHandInteraction(origin)) Save(origin.gameObject.scene);
    }

    /// <summary>VR_SampleScene を開いて設定する（batchmode 用）。</summary>
    public static void Run() => Setup(EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single));

    /// <summary>XR Origin・カメラ・手・キューブを置いて保存する。XR Origin があれば手だけ足す。</summary>
    static void Setup(UnityEngine.SceneManagement.Scene scene)
    {
        var existing = Object.FindFirstObjectByType<XROrigin>();
        if (existing != null)
        {
            Debug.Log("[AndroidXRSceneSetup] XR Origin は既にあります（手の Interactor が無ければ足します）");
            if (AddHandInteraction(existing)) Save(scene);
            return;
        }

        var originGo = new GameObject("XR Origin");
        var offsetGo = new GameObject("Camera Offset");
        offsetGo.transform.SetParent(originGo.transform, false);

        var camera = Camera.main;
        if (camera == null)
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camera = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
        }
        camera.transform.SetParent(offsetGo.transform, false);
        camera.transform.localPosition = Vector3.zero;
        camera.transform.localRotation = Quaternion.identity;
        camera.nearClipPlane = 0.01f;

        var tpd = GetOrAdd<TrackedPoseDriver>(camera.gameObject);
        tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
        tpd.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
        tpd.positionInput = new InputActionProperty(Action("Position", "Vector3", "<XRHMD>/centerEyePosition"));
        tpd.rotationInput = new InputActionProperty(Action("Rotation", "Quaternion", "<XRHMD>/centerEyeRotation"));
        tpd.trackingStateInput = new InputActionProperty(Action("Tracking State", "Integer", "<XRHMD>/trackingState"));

        var origin = originGo.AddComponent<XROrigin>();
        origin.Origin = originGo;
        origin.CameraFloorOffsetObject = offsetGo;
        origin.Camera = camera;
        origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
        origin.CameraYOffset = 1.5f;

        AddHandInteraction(origin);

        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "Reference Cube";
        cube.transform.position = new Vector3(0f, 1.5f, 1.5f);
        cube.transform.localScale = Vector3.one * 0.2f;
        MakeGrabbable(cube);

        Save(scene);
        Debug.Log($"[AndroidXRSceneSetup] XR Origin を追加しました: {scene.path}");
    }

    static void Save(UnityEngine.SceneManagement.Scene scene)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>go に T が無ければ足して返す。</summary>
    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var component = go.GetComponent<T>();
        return component != null ? component : go.AddComponent<T>();
    }

    /// <summary>
    /// 手でつかめるようにする（XRGrabInteractable、Use Dynamic Attach、Kinematic の Rigidbody）。離した場所に止まる。
    /// </summary>
    public static XRGrabInteractable MakeGrabbable(GameObject go)
    {
        var grab = GetOrAdd<XRGrabInteractable>(go);
        grab.useDynamicAttach = true;
        var body = go.GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        return grab;
    }

    /// <summary>
    /// Camera Offset の下に左右の手（Near-Far・Poke Interactor）を置き、手の追跡中だけ有効にする（XR Input Modality Manager）。
    /// すでにあれば何もせず false を返す。
    /// </summary>
    public static bool AddHandInteraction(XROrigin origin)
    {
        var parent = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;
        if (parent.Find("Left Hand Interaction") != null) return false;

        if (Object.FindFirstObjectByType<XRInteractionManager>() == null)
            new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();

        var modality = GetOrAdd<XRInputModalityManager>(origin.gameObject);
        modality.leftHand = CreateHand(parent, "Left");
        modality.rightHand = CreateHand(parent, "Right");
        Debug.Log("[AndroidXRSceneSetup] 手の Interactor を追加しました（Near-Far / Poke）");
        return true;
    }

    /// <summary>
    /// 片手分（Pinch Point・Near-Far Interactor と Line Visual・Poke Interactor）を作る。side は "Left" / "Right"。
    /// </summary>
    static GameObject CreateHand(Transform parent, string side)
    {
        var hand = new GameObject($"{side} Hand Interaction");
        hand.transform.SetParent(parent, false);

        var pinchPoint = new GameObject("Pinch Point");
        pinchPoint.transform.SetParent(hand.transform, false);
        AddPoseDriver(pinchPoint, side, "pinch");

        var nearFarGo = new GameObject("Near-Far Interactor");
        nearFarGo.transform.SetParent(hand.transform, false);
        AddPoseDriver(nearFarGo, side, "aim");
        var near = nearFarGo.AddComponent<SphereInteractionCaster>();
        near.castOrigin = pinchPoint.transform;
        near.castRadius = 0.04f;
        var far = nearFarGo.AddComponent<CurveInteractionCaster>();
        far.enableStabilization = true;
        var nearFar = nearFarGo.AddComponent<NearFarInteractor>();
        nearFar.handedness = side == "Left" ? InteractorHandedness.Left : InteractorHandedness.Right;
        nearFar.nearInteractionCaster = near;
        nearFar.farInteractionCaster = far;
        nearFar.enableUIInteraction = false;
        nearFar.selectInput = Button($"{side} Select", side,
            new[] { "<XRHandDevice>{H}/pinchTouched", "<XRHandDevice>{H}/graspFirm", "<HandInteraction>{H}/pinchTouched", "<HandInteraction>{H}/graspFirm" },
            new[] { "<XRHandDevice>{H}/pinchValue", "<XRHandDevice>{H}/graspValue", "<HandInteraction>{H}/pinchValue", "<HandInteraction>{H}/graspValue" });
        nearFar.activateInput = new XRInputButtonReader($"{side} Activate", $"{side} Activate Value", false, XRInputButtonReader.InputSourceMode.Unused);

        var lineGo = new GameObject("Line Visual");
        lineGo.transform.SetParent(nearFarGo.transform, false);
        var line = lineGo.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.widthMultiplier = 1f;
        line.widthCurve = AnimationCurve.Linear(0f, 0.005f, 1f, 0.002f);
        line.numCapVertices = 4;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sharedMaterial = LineMaterial();
        var visual = lineGo.AddComponent<CurveVisualController>();
        visual.lineRenderer = line;
        visual.curveInteractionDataProvider = nearFar;
        visual.customizeLinePropertiesForState = true;

        var pokeGo = new GameObject("Poke Interactor");
        pokeGo.transform.SetParent(hand.transform, false);
        AddPoseDriver(pokeGo, side, "poke");
        var poke = pokeGo.AddComponent<XRPokeInteractor>();
        poke.handedness = nearFar.handedness;
        poke.enableUIInteraction = false;

        return hand;
    }

    /// <summary>Hand Interaction Profile の aim / pinch / poke の姿勢を Tracked Pose Driver で反映する。</summary>
    static void AddPoseDriver(GameObject go, string side, string pose)
    {
        var tpd = go.AddComponent<TrackedPoseDriver>();
        tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
        tpd.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
        var h = "{" + side + "Hand}";
        var control = pose == "aim" ? "pointer" : pose;
        tpd.positionInput = new InputActionProperty(Action($"{side} {pose} Position", "Vector3", $"<HandInteraction>{h}/{control}Position"));
        tpd.rotationInput = new InputActionProperty(Action($"{side} {pose} Rotation", "Quaternion", $"<HandInteraction>{h}/{control}Rotation"));
        tpd.trackingStateInput = new InputActionProperty(Action($"{side} {pose} Tracking State", "Integer", $"<HandInteraction>{h}/trackingState"));
    }

    /// <summary>ボタンと値の 2 つのアクションで読む XRInputButtonReader を作る。バインドの {H} は {LeftHand} / {RightHand} に置き換える。</summary>
    static XRInputButtonReader Button(string name, string side, string[] buttonBindings, string[] valueBindings)
    {
        var h = "{" + side + "Hand}";
        var reader = new XRInputButtonReader(name, name + " Value", false, XRInputButtonReader.InputSourceMode.InputAction);
        var performed = new InputAction(name, InputActionType.Button);
        foreach (var b in buttonBindings) performed.AddBinding(b.Replace("{H}", h));
        var value = new InputAction(name + " Value", InputActionType.Value, expectedControlType: "Axis");
        foreach (var b in valueBindings) value.AddBinding(b.Replace("{H}", h));
        reader.inputActionPerformed = performed;
        reader.inputActionValue = value;
        return reader;
    }

    static InputAction Action(string name, string controlType, string binding)
    {
        var action = new InputAction(name, expectedControlType: controlType);
        action.AddBinding(binding);
        return action;
    }

    /// <summary>手のレイの線のマテリアル（URP の Particles/Unlit、半透明）を返す。無ければ作って保存する。</summary>
    static Material LineMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(LineMaterialPath);
        if (material != null) return material;
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        material = new Material(shader) { name = "HandRay" };
        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 1);
            material.SetFloat("_Blend", 0);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
        if (!AssetDatabase.IsValidFolder("Assets/AndroidXR")) AssetDatabase.CreateFolder("Assets", "AndroidXR");
        if (!AssetDatabase.IsValidFolder("Assets/AndroidXR/Materials")) AssetDatabase.CreateFolder("Assets/AndroidXR", "Materials");
        AssetDatabase.CreateAsset(material, LineMaterialPath);
        return material;
    }
}
