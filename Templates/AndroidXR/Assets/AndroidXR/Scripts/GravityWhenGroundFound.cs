// Copyright (c) 2026 Takahiro Miyaura
// SPDX-License-Identifier: BSL-1.0
// Distributed under the Boost Software License, Version 1.0.
// See https://www.boost.org/LICENSE_1_0.txt

using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// 真下に面（空間メッシュのコライダーなど）が見つかるまで Rigidbody を止めておき、見つかったら重力で落とす。
/// resetBelow より下に落ちたら最初の位置に戻す。waitUntilGrabbed が ON なら、一度つかんで離すまで浮かせておく。
/// つかまれている間（XRI の XRGrabInteractable・MRTK3 の ObjectManipulator）は Rigidbody に触らない。
///
/// Keeps the Rigidbody kinematic until a surface (e.g. the spatial mesh collider) is found below, then lets it fall.
/// Resets to the start pose when it falls below resetBelow. With waitUntilGrabbed, it floats until grabbed and released once.
/// While an interactor holds it, this component leaves the Rigidbody alone.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class GravityWhenGroundFound : MonoBehaviour
{
    [SerializeField] float maxGroundDistance = 3f;
    [SerializeField] float resetBelow = -3f;
    [Tooltip("ON: 一度つかんで離すまで浮かせておく / Float until grabbed and released once")]
    [SerializeField] bool waitUntilGrabbed;

    Rigidbody body;
    XRBaseInteractable interactable;
    Vector3 startPosition;
    Quaternion startRotation;
    bool released;
    bool grabbedOnce;

    bool IsHeld => interactable != null && interactable.isSelected;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        interactable = GetComponent<XRBaseInteractable>();
        startPosition = transform.position;
        startRotation = transform.rotation;
        body.isKinematic = true;
        if (body.collisionDetectionMode == CollisionDetectionMode.Discrete)
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
    }

    void OnEnable()
    {
        if (interactable != null) interactable.selectExited.AddListener(OnSelectExited);
    }

    void OnDisable()
    {
        if (interactable != null) interactable.selectExited.RemoveListener(OnSelectExited);
    }

    /// <summary>離されたら、面が見つかっていれば落とす。</summary>
    void OnSelectExited(SelectExitEventArgs args)
    {
        if (interactable.isSelected) return;
        grabbedOnce = true;
        if (released) body.isKinematic = false;
    }

    void FixedUpdate()
    {
        if (IsHeld) return;

        if (released)
        {
            if (transform.position.y < resetBelow) ResetToStart();
            return;
        }

        if (waitUntilGrabbed && !grabbedOnce) return;
        var origin = transform.position + Vector3.down * 0.2f;
        if (Physics.Raycast(origin, Vector3.down, maxGroundDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            released = true;
            body.isKinematic = false;
            Debug.Log($"[GravityWhenGroundFound] {name}: ground found, falling");
        }
    }

    /// <summary>最初の位置・向きに戻して止める（リセットボタンから呼ぶ）。</summary>
    public void ResetToStart()
    {
        if (IsHeld) return;
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.isKinematic = true;
        transform.SetPositionAndRotation(startPosition, startRotation);
        released = false;
        grabbedOnce = false;
    }
}
