//using LZWPCore;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(LineRenderer))]
public class RaycastPointer : NetworkBehaviour
{
    [SerializeField] private float maxDistance = 20.0f;
    [SerializeField] private LayerMask interactableLayer = ~0;
    [SerializeField] private Transform rayOrigin;
    [SerializeField] private float mouseSensitivity = 0.1f;

    [SerializeField] private float scrollSpeed = 3.0f;
    [SerializeField] private float minGrabDistance = 0.5f;
    [SerializeField] private float maxGrabDistance = 15.0f;

    [Header("LZWPCore Flystick")]
    [SerializeField] private int flystickIndex = 0;
    [SerializeField] private float snapTurnAngle = 90.0f;

    private LineRenderer lineRenderer;
    private GrabbableObject grabbedObject = null;
    private float currentHoldDistance;

    public Transform RayOrigin => rayOrigin;
    public bool IsHoldingObject => grabbedObject != null;

    private InteractableHighlight currentHoveredTarget;

    private readonly NetworkVariable<Vector3> networkHitPoint = new(
        writePerm: NetworkVariableWritePermission.Server,
        readPerm: NetworkVariableReadPermission.Everyone
    );

    private readonly NetworkVariable<bool> networkHasHit = new(
        writePerm: NetworkVariableWritePermission.Server,
        readPerm: NetworkVariableReadPermission.Everyone
    );

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.positionCount = 2;
        if (rayOrigin == null) rayOrigin = transform;
    }

    public override void OnNetworkSpawn()
    {
        networkHitPoint.OnValueChanged += OnHitPointChanged;
    }

    public override void OnNetworkDespawn()
    {
        networkHitPoint.OnValueChanged -= OnHitPointChanged;
    }

    private void Update()
    {
        if (IsServer)
        {
            UpdateAimWithMouse();
            //HandleSnapTurnInput();
            HandleGrabInput();
            PerformRaycast();
            HandleHoverHighlight();
            HandleDistanceAdjustment();
            HandleToolToggleInput();

            if (grabbedObject != null && !grabbedObject.IsGrabbed)
            {
                grabbedObject = null;
            }
        }

        UpdateVisualLine();
    }

    /*
     * 
    private FlystickData GetFlystick()
    {
        var input = LzwpCoreManager.Input;
        if (input == null || input.flystickData == null || flystickIndex < 0 || flystickIndex >= input.flystickData.Count)
            return null;

        return input.flystickData[flystickIndex];
    }

    private void HandleSnapTurnInput()
    {
        FlystickData flystick = GetFlystick();
        if (flystick == null) return;

        // Przycisk 1 (lewy) - obrót kamery / uk³adu odniesienia o -90 stopni
        if (flystick.GetButton(FlystickButtonID.Button1).wasPressed)
        {
            RotateViewer(-snapTurnAngle);
        }

        // Przycisk 4 (prawy) - obrót kamery / uk³adu odniesienia o +90 stopni
        if (flystick.GetButton(FlystickButtonID.Button4).wasPressed)
        {
            RotateViewer(snapTurnAngle);
        }
    }

    private void RotateViewer(float yawDelta)
    {
        if (LzwpCoreOrigin.Instance == null) return;

        // Jeœli na uk³adzie odniesienia jest komponent ruchu, u¿ywamy jego metody Rotate()
        // (bezpoœredni zapis do transform zosta³by przez niego nadpisany w ka¿dej klatce)
        if (LzwpCoreOrigin.Instance.TryGetComponent<LzwpCoreMovementController>(out var movementController))
        {
            movementController.Rotate(yawDelta);
        }
        else
        {
            // W przeciwnym razie obracamy bezpoœrednio LzwpCoreOrigin (synchronizowane automatycznie w klastrze)
            LzwpCoreOrigin.Instance.transform.Rotate(Vector3.up, yawDelta, Space.World);
        }
    }

    private void HandleToolToggleInput()
    {
        if (GameManager.Instance == null) return;

        Keyboard keyboard = Keyboard.current;
        FlystickData flystick = GetFlystick();

        // Klawisz N lub Przycisk 2 na kontrolerze - prze³¹czenie notatnika
        bool toggleNotebook = (keyboard != null && keyboard.nKey.wasPressedThisFrame) ||
                              (flystick != null && flystick.GetButton(FlystickButtonID.Button2).wasPressed);
        if (toggleNotebook)
        {
            GameManager.Instance.ToggleNotebookSocket();
        }

        // Klawisz C - prze³¹czenie kalkulatora
        if (keyboard != null && keyboard.cKey.wasPressedThisFrame)
        {
            GameManager.Instance.ToggleCalculatorSocket();
        }

        // Klawisz P lub Przycisk 3 na kontrolerze - przejœcie do nastêpnego pokoju (debug / test)
        bool nextRoom = (keyboard != null && keyboard.pKey.wasPressedThisFrame) ||
                        (flystick != null && flystick.GetButton(FlystickButtonID.Button3).wasPressed);
        if (nextRoom)
        {
            GameManager.Instance.GoToNextRoom();
        }
    }

    private void HandleGrabInput()
    {
        Mouse mouse = Mouse.current;
        FlystickData flystick = GetFlystick();

        // Lewy przycisk myszy lub Spust (Fire) na kontrolerze
        bool grabPressed = (mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                           (flystick != null && flystick.GetButton(FlystickButtonID.Fire).wasPressed);

        if (grabPressed)
        {
            if (grabbedObject != null && (!grabbedObject.IsGrabbed || grabbedObject == null))
            {
                grabbedObject = null;
            }

            if (grabbedObject != null)
            {
                grabbedObject.Drop();
                grabbedObject = null;
                return;
            }

            Ray ray = new Ray(rayOrigin.position, rayOrigin.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, interactableLayer))
            {
                if (hit.collider.TryGetComponent<GrabbableObject>(out var targetObject))
                {
                    grabbedObject = targetObject;
                    currentHoldDistance = hit.distance;
                    grabbedObject.Grab(rayOrigin, hit.distance);
                }
                else if (hit.collider.TryGetComponent<IInteractable>(out var interactable))
                {
                    interactable.Interact(this, hit);
                }
            }
        }
    }

    private void HandleDistanceAdjustment()
    {
        if (grabbedObject == null) return;

        float verticalInput = 0f;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.upArrowKey.isPressed)
            {
                verticalInput += 1f; // Oddalanie (w przód)
            }
            if (Keyboard.current.downArrowKey.isPressed)
            {
                verticalInput -= 1f; // Przybli¿anie (do gracza)
            }
        }

        // Oœ pionowa (indeks 1) ga³ki analogowej kontrolera Flystick
        FlystickData flystick = GetFlystick();
        if (flystick != null && flystick.joysticks != null && flystick.joysticks.Length > 1)
        {
            verticalInput += flystick.joysticks[1];
        }

        if (Mathf.Abs(verticalInput) > 0.01f)
        {
            currentHoldDistance += verticalInput * scrollSpeed * Time.deltaTime;
            currentHoldDistance = Mathf.Clamp(currentHoldDistance, minGrabDistance, maxGrabDistance);

            grabbedObject.UpdateHoldDistance(currentHoldDistance);
        }
    }

    */

    private void HandleToolToggleInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || GameManager.Instance == null) return;

        // Klawisz N - prze³¹czenie notatnika
        if (keyboard.nKey.wasPressedThisFrame)
        {
            GameManager.Instance.ToggleNotebookSocket();
        }

        // Klawisz C - prze³¹czenie kalkulatora
        if (keyboard.cKey.wasPressedThisFrame)
        {
            GameManager.Instance.ToggleCalculatorSocket();
        }

        // Klawisz P - przejœcie do nastêpnego pokoju (debug / test)
        if (keyboard.pKey.wasPressedThisFrame)
        {
            GameManager.Instance.GoToNextRoom();
        }
    }

    private void HandleGrabInput()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (grabbedObject != null && (!grabbedObject.IsGrabbed || grabbedObject == null))
            {
                grabbedObject = null;
            }

            if (grabbedObject != null)
            {
                grabbedObject.Drop();
                grabbedObject = null;
                return;
            }

            Ray ray = new Ray(rayOrigin.position, rayOrigin.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, interactableLayer))
            {
                if (hit.collider.TryGetComponent<GrabbableObject>(out var targetObject))
                {
                    grabbedObject = targetObject;
                    currentHoldDistance = hit.distance;
                    grabbedObject.Grab(rayOrigin, hit.distance);
                }
                else if (hit.collider.TryGetComponent<IInteractable>(out var interactable))
                {
                    interactable.Interact(this, hit);
                }
            }
        }
    }

    private void HandleDistanceAdjustment()
    {
        if (grabbedObject == null) return;

        float verticalInput = 0f;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.upArrowKey.isPressed)
            {
                verticalInput += 1f; // Oddalanie (w przód)
            }
            if (Keyboard.current.downArrowKey.isPressed)
            {
                verticalInput -= 1f; // Przybli¿anie (do gracza)
            }
        }

        if (Mathf.Abs(verticalInput) > 0.01f)
        {
            currentHoldDistance += verticalInput * scrollSpeed * Time.deltaTime;
            currentHoldDistance = Mathf.Clamp(currentHoldDistance, minGrabDistance, maxGrabDistance);

            grabbedObject.UpdateHoldDistance(currentHoldDistance);
        }
    }

    //===============================================

    private void HandleHoverHighlight()
    {
        Ray ray = new Ray(rayOrigin.position, rayOrigin.forward);
        InteractableHighlight newHovered = null;

        if (grabbedObject == null)
        {
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, interactableLayer))
            {
                newHovered = hit.collider.GetComponentInParent<InteractableHighlight>();
            }
        }

        if (newHovered != currentHoveredTarget)
        {
            if (currentHoveredTarget != null)
            {
                currentHoveredTarget.SetHighlight(false);
            }

            if (newHovered != null)
            {
                newHovered.SetHighlight(true);
            }

            currentHoveredTarget = newHovered;
        }
    }

    private void UpdateAimWithMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;

        Vector3 currentRot = transform.localEulerAngles;
        float newPitch = currentRot.x - delta.y;
        float newYaw = currentRot.y + delta.x;

        transform.localRotation = Quaternion.Euler(newPitch, newYaw, 0f);
    }

    private void PerformRaycast()
    {
        Ray ray = new Ray(rayOrigin.position, rayOrigin.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, interactableLayer))
        {
            networkHitPoint.Value = hit.point;
            networkHasHit.Value = true;
        }
        else
        {
            networkHitPoint.Value = rayOrigin.position + rayOrigin.forward * maxDistance;
            networkHasHit.Value = false;
        }
    }

    private void UpdateVisualLine()
    {
        lineRenderer.SetPosition(0, rayOrigin.position);
        lineRenderer.SetPosition(1, networkHitPoint.Value);
    }

    private void OnHitPointChanged(Vector3 previousValue, Vector3 newValue)
    {
        UpdateVisualLine();
    }

    public void ForceGrab(GrabbableObject obj, float distance)
    {
        if (obj == null) return;

        grabbedObject = obj;
        currentHoldDistance = distance;
        grabbedObject.Grab(rayOrigin, currentHoldDistance);
    }
}