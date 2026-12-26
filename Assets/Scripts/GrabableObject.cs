using Unity.Netcode;
using UnityEngine;
using System;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NetworkObject))]
public class GrabbableObject : NetworkBehaviour, IInteractable
{
    public event Action OnGrabbed;
    public event Action OnDropped;

    public enum BoundaryAction
    {
        None,
        Reset,
        Despawn
    }

    [Header("Boundary")]
    [SerializeField] private BoundaryAction boundaryAction = BoundaryAction.Reset;
    [SerializeField] private float maxDistanceFromSpawn = 10.0f;

    [Header("Physics Follow")]
    [SerializeField] private float followSpeed = 15f;
    [SerializeField] private float maxFollowVelocity = 20f;
    [SerializeField] private float rotationSpeed = 15f;

    private Rigidbody rb;
    private Transform pointerTransform;
    private float grabDistance;
    private Quaternion initialRotationOffset;
    private bool isGrabbed = false;
    private bool isResettable = true;

    private bool originalUseGravity;
    private CollisionDetectionMode originalCollisionMode;

    private Vector3 initialPosition;
    private Quaternion initialRotation;

    public bool IsGrabbed => isGrabbed;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        originalUseGravity = rb.useGravity;
        originalCollisionMode = rb.collisionDetectionMode;
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            initialPosition = transform.position;
            initialRotation = transform.rotation;
        }
    }

    private void FixedUpdate()
    {
        if (!IsServer) return;

        if (isGrabbed && pointerTransform != null)
        {
            // 1. P³ynne pod¹¿anie za pozycj¹ z zachowaniem kolizji
            Vector3 targetPosition = pointerTransform.position + (pointerTransform.forward * grabDistance);
            Vector3 positionDelta = targetPosition - rb.position;

            Vector3 desiredVelocity = positionDelta * followSpeed;
            if (desiredVelocity.magnitude > maxFollowVelocity)
            {
                desiredVelocity = desiredVelocity.normalized * maxFollowVelocity;
            }
            rb.linearVelocity = desiredVelocity;

            // 2. P³ynne pod¹¿anie za rotacj¹ z zachowaniem kolizji
            Quaternion targetRotation = pointerTransform.rotation * initialRotationOffset;
            Quaternion rotationDelta = targetRotation * Quaternion.Inverse(rb.rotation);

            rotationDelta.ToAngleAxis(out float angleInDegrees, out Vector3 rotationAxis);
            if (angleInDegrees > 180f) angleInDegrees -= 360f;

            if (Mathf.Abs(angleInDegrees) > 0.1f && !float.IsNaN(rotationAxis.x))
            {
                Vector3 angularDisplacement = rotationAxis.normalized * (angleInDegrees * Mathf.Deg2Rad);
                rb.angularVelocity = angularDisplacement * rotationSpeed;
            }
            else
            {
                rb.angularVelocity = Vector3.zero;
            }
        }

        CheckBoundaryDistance();
    }

    private void CheckBoundaryDistance()
    {
        if (boundaryAction == BoundaryAction.None) return;

        float distance = Vector3.Distance(transform.position, initialPosition);
        if (distance > maxDistanceFromSpawn)
        {
            HandleBoundaryExceeded();
        }
    }

    private void HandleBoundaryExceeded()
    {
        if (isGrabbed)
        {
            Drop();
        }

        if (boundaryAction == BoundaryAction.Reset)
        {
            if (rb != null && !rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            transform.position = initialPosition;
            transform.rotation = initialRotation;
        }
        else if (boundaryAction == BoundaryAction.Despawn)
        {
            if (NetworkObject != null && NetworkObject.IsSpawned)
            {
                if (NetworkObject.IsSceneObject == true)
                {
                    NetworkObject.Despawn(false);
                    gameObject.SetActive(false);
                }
                else
                {
                    NetworkObject.Despawn(destroy: true);
                }
            }
        }
    }

    public void Interact() { }

    public void Grab(Transform pointer, float distance)
    {
        if (!IsServer) return;

        isGrabbed = true;
        pointerTransform = pointer;
        grabDistance = distance;

        initialRotationOffset = Quaternion.Inverse(pointer.rotation) * rb.rotation;

        rb.isKinematic = false;
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        OnGrabbed?.Invoke();
    }

    public void UpdateHoldDistance(float newDistance)
    {
        if (!IsServer) return;

        grabDistance = newDistance;
    }

    public void Drop()
    {
        if (!IsServer) return;

        isGrabbed = false;
        pointerTransform = null;

        rb.useGravity = originalUseGravity;
        rb.collisionDetectionMode = originalCollisionMode;

        OnDropped?.Invoke();
    }

    private void OnDrawGizmosSelected()
    {
        if (boundaryAction == BoundaryAction.None) return;

        Gizmos.color = Color.yellow;
        Vector3 center = Application.isPlaying ? initialPosition : transform.position;
        Gizmos.DrawWireSphere(center, maxDistanceFromSpawn);
    }

    public bool IsResettable
    {
        get => isResettable;
        set => isResettable = value;
    }

    public void ResetToOrigin()
    {
        if (!IsServer) return;

        if (isResettable) HandleBoundaryExceeded();
    }
}