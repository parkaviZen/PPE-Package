using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Desktop walkthrough (same controls as the Tooling U labs):
///   Right mouse button + drag : look around (yaw on the body, pitch on the camera)
///   W A S D / Arrow keys       : walk (always on the floor plane, never up/down)
///   E / Q                      : rotate clockwise / counter-clockwise
///   Mouse wheel                : zoom (field of view)
///   Left click                 : interact with the highlighted SequencerInteractable
///
/// Works with both rigs used in the project:
///   PPE      : Player (CharacterController) -> child Main Camera
///   Seq-Pot  : Main Camera itself carries the CharacterController
/// If a WalkthroughController also sits on a parent (e.g. "System" above the camera) that parent copy
/// switches itself off and forwards calls to the active one, so the view no longer orbits around the parent.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class WalkthroughController : MonoBehaviour
{
    public static WalkthroughController Active { get; private set; }

    [Header("References")]
    public Camera playerCamera;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 4f;
    [SerializeField] private float gravity = 0f;
    [SerializeField] private bool enableGravity = false;
    [SerializeField] private float keyboardTurnSpeed = 90f;
    [Tooltip("How fast walking speeds up / slows down (higher = snappier).")]
    [SerializeField] private float moveAcceleration = 12f;
    [Tooltip("Keep the eye height constant: the view never climbs onto objects or gets pushed up by animated tools.")]
    [SerializeField] private bool lockHeight = true;
    [Tooltip("Walking (WASD / arrows) is switched off. The view can still look around, zoom and click; the sequence moves the camera to the right position for each step instead.")]
    [SerializeField] private bool lockWalking = false;
    [Tooltip("Turning the view (right mouse drag, Q / E) is switched off. The sequence sets the view direction for each step.")]
    [SerializeField] private bool lockLooking = false;

    [Header("Right Mouse Look")]
    [SerializeField] private float mouseSensitivity = 0.15f;
    [SerializeField] private float minimumPitch = -80f;
    [SerializeField] private float maximumPitch = 80f;
    [Tooltip("Largest mouse movement (pixels) accepted in one frame - removes the jump when the cursor gets locked.")]
    [SerializeField] private float maxMouseDeltaPerFrame = 80f;

    [Header("Scroll Zoom")]
    [SerializeField] private float zoomSpeed = 2f;
    [SerializeField] private float minimumFieldOfView = 25f;
    [SerializeField] private float maximumFieldOfView = 75f;

    [Header("Interaction Settings")]
    [SerializeField] private float interactionDistance = 50f;
    [SerializeField] private LayerMask interactableLayer = ~0;

    [Header("Camera Position Change")]
    [Tooltip("CanvasGroup of the full-screen black fade image.")]
    [SerializeField] private CanvasGroup fadeCanvasGroup;
    [SerializeField] private float fadeOutDuration = 0.5f;
    [SerializeField] private float blackScreenDuration = 0.1f;
    [SerializeField] private float fadeInDuration = 0.5f;

    [Header("Room Bounds (optional)")]
    [Tooltip("Keep the player inside a rectangle on the floor (world X / Z), e.g. so it cannot walk out of the PPE room. Off by default.")]
    [SerializeField] private bool clampToBounds = false;
    [SerializeField] private Vector2 minBoundsXZ = new Vector2(-5f, -5f);
    [SerializeField] private Vector2 maxBoundsXZ = new Vector2(5f, 5f);

    private CharacterController characterController;
    private bool cameraIsSelf;          // Seq-Pot rig: the camera is this object
    private float yaw;
    private float cameraPitch;
    private float lockedY;
    private Vector3 planarVelocity;
    private float verticalVelocity;
    private int ignoreMouseFrames;

    private Vector3 lastPosition;
    private Quaternion lastRotation;
    private Quaternion lastCameraLocalRotation;

    private bool isLooking;
    private bool isCameraChanging;
    private bool isMovementLocked = false;
    private bool isDuplicate;

    private PotRedressing.SequencerInteractable currentHoveredInteractable;

    /// <summary>True = the view cannot be turned by the mouse or keys.</summary>
    public bool LockLooking
    {
        get { return Forward() != null ? Forward().LockLooking : lockLooking; }
        set
        {
            if (Forward() != null) { Forward().LockLooking = value; return; }
            lockLooking = value;
            if (lockLooking) StopMouseLook();
        }
    }

    /// <summary>True = no walking; only the sequence moves the camera.</summary>
    public bool LockWalking
    {
        get { return Forward() != null ? Forward().LockWalking : lockWalking; }
        set
        {
            if (Forward() != null) { Forward().LockWalking = value; return; }
            lockWalking = value;
            if (lockWalking) planarVelocity = Vector3.zero;
        }
    }

    public bool IsMovementLocked
    {
        get { return Forward() != null ? Forward().IsMovementLocked : isMovementLocked; }
        set
        {
            if (Forward() != null) { Forward().IsMovementLocked = value; return; }
            isMovementLocked = value;
            if (isMovementLocked)
            {
                StopMouseLook();
                ClearHover();
                planarVelocity = Vector3.zero;
            }
        }
    }

    // A disabled duplicate forwards everything to the active controller.
    private WalkthroughController Forward()
    {
        return (isDuplicate && Active != null && Active != this) ? Active : null;
    }

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();

        // Another WalkthroughController below this one (e.g. on the Main Camera under "System")?
        // Then this one is a duplicate: two controllers made movement double speed and made the view
        // orbit around the parent's pivot (camera "rotating far away").
        foreach (var other in GetComponentsInChildren<WalkthroughController>(true))
        {
            if (other != this)
            {
                // Hand this copy's interaction settings to the active controller (in Seq-Pot the camera copy
                // had its interactable layer set to "Nothing", so clicking tools stopped working).
                if (other.interactableLayer.value == 0) other.interactableLayer = interactableLayer;
                if (other.interactionDistance < interactionDistance) other.interactionDistance = interactionDistance;
                if (other.fadeCanvasGroup == null) other.fadeCanvasGroup = fadeCanvasGroup;
                // The duplicate's own capsule would otherwise stay in the world as an invisible pillar
                // (in PPE it sits right where the player starts and pushes / blocks the camera).
                var ownController = GetComponent<CharacterController>();
                if (ownController != null) ownController.enabled = false;
                isDuplicate = true;
                enabled = false;
                return;
            }
        }

        // The active controller must be able to raycast interactables.
        if (interactableLayer.value == 0) interactableLayer = ~0;

        if (playerCamera == null)
            playerCamera = GetComponent<Camera>() != null ? GetComponent<Camera>() : GetComponentInChildren<Camera>();
        cameraIsSelf = playerCamera != null && playerCamera.transform == transform;

        // Player and its children on Ignore Raycast (layer 2) so interaction raycasts never hit the player.
        SetLayerRecursively(gameObject, 2);

        SetupFadeCanvas();
        SyncFromTransform();
        Active = this;
    }

    private void OnEnable()
    {
        if (!isDuplicate) Active = this;
    }

    private static void SetLayerRecursively(GameObject obj, int newLayer)
    {
        if (obj == null) return;
        obj.layer = newLayer;
        foreach (Transform child in obj.transform)
        {
            if (child != null) SetLayerRecursively(child.gameObject, newLayer);
        }
    }

    /// <summary>Re-read yaw / pitch / eye height after the transform was moved from outside
    /// (SequenceHelperFunctions.PlayerPosChange, CameraPosChange, animation...).</summary>
    public void SyncFromTransform()
    {
        if (Forward() != null) { Forward().SyncFromTransform(); return; }

        Vector3 e = transform.eulerAngles;
        yaw = e.y;
        if (cameraIsSelf)
        {
            cameraPitch = Mathf.Clamp(NormalizeAngle(e.x), minimumPitch, maximumPitch);
        }
        else if (playerCamera != null)
        {
            cameraPitch = Mathf.Clamp(NormalizeAngle(playerCamera.transform.localEulerAngles.x), minimumPitch, maximumPitch);
        }
        lockedY = transform.position.y;
        planarVelocity = Vector3.zero;
        verticalVelocity = 0f;
        ApplyRotation();
        RememberPose();
    }

    private Coroutine lookRoutine;

    /// <summary>Smoothly turns the view (and optionally the field of view) to a new direction without moving
    /// the camera. Used by the sequence to frame each step's tool animation.</summary>
    public void SmoothLookTo(Quaternion rotation, float duration, float fieldOfView = 0f)
    {
        if (Forward() != null) { Forward().SmoothLookTo(rotation, duration, fieldOfView); return; }
        if (lookRoutine != null) StopCoroutine(lookRoutine);
        lookRoutine = StartCoroutine(SmoothLookRoutine(rotation, duration, fieldOfView));
    }

    private IEnumerator SmoothLookRoutine(Quaternion rotation, float duration, float fieldOfView)
    {
        Vector3 e = rotation.eulerAngles;
        float targetYaw = e.y;
        float targetPitch = Mathf.Clamp(NormalizeAngle(e.x), minimumPitch, maximumPitch);
        float startYaw = yaw, startPitch = cameraPitch;
        float startFov = playerCamera != null ? playerCamera.fieldOfView : 60f;
        float targetFov = fieldOfView > 0f ? fieldOfView : startFov;

        float t = 0f;
        float d = Mathf.Max(0.01f, duration);
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / d;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            yaw = Mathf.LerpAngle(startYaw, targetYaw, k);
            cameraPitch = Mathf.Lerp(startPitch, targetPitch, k);
            if (playerCamera != null) playerCamera.fieldOfView = Mathf.Lerp(startFov, targetFov, k);
            ApplyRotation();
            RememberPose();
            yield return null;
        }
        yaw = targetYaw; cameraPitch = targetPitch;
        ApplyRotation();
        RememberPose();
        lookRoutine = null;
    }

    private void RememberPose()
    {
        lastPosition = transform.position;
        lastRotation = transform.rotation;
        if (playerCamera != null) lastCameraLocalRotation = playerCamera.transform.localRotation;
    }

    private bool MovedFromOutside()
    {
        if ((transform.position - lastPosition).sqrMagnitude > 0.0004f) return true;
        if (Quaternion.Angle(transform.rotation, lastRotation) > 0.1f) return true;
        if (!cameraIsSelf && playerCamera != null &&
            Quaternion.Angle(playerCamera.transform.localRotation, lastCameraLocalRotation) > 0.1f) return true;
        return false;
    }

    private void Update()
    {
        if (MovedFromOutside())
            SyncFromTransform();

        // No control during fade/camera change or when locked by onboarding/modals.
        if (isCameraChanging || isMovementLocked)
        {
            RememberPose();
            return;
        }

        if (!lockLooking)
        {
            HandleRightMouseLook();
            HandleKeyboardRotation();
        }
        ApplyRotation();
        if (!lockWalking) HandleMovement();
        HandleZoom();
        HandleInteractionRaycast();

        RememberPose();
    }

    private void SetupFadeCanvas()
    {
        if (fadeCanvasGroup == null)
            return;

        fadeCanvasGroup.alpha = 0f;
        fadeCanvasGroup.blocksRaycasts = false;
        fadeCanvasGroup.interactable = false;
        fadeCanvasGroup.gameObject.SetActive(true);
    }

    // ------------------------------------------------------------------ look / rotate
    private void HandleRightMouseLook()
    {
        if (RightMousePressedThisFrame())
        {
            isLooking = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ignoreMouseFrames = 2;           // the cursor warp on lock produces a large false delta
            ClearHover();
        }

        if (RightMouseReleasedThisFrame() || (isLooking && !RightMouseHeld()))
            StopMouseLook();

        if (!isLooking || playerCamera == null)
            return;

        Vector2 mouseDelta = GetMouseDelta();
        if (ignoreMouseFrames > 0)
        {
            ignoreMouseFrames--;
            return;
        }
        mouseDelta = Vector2.ClampMagnitude(mouseDelta, maxMouseDeltaPerFrame);

        yaw += mouseDelta.x * mouseSensitivity;
        cameraPitch = Mathf.Clamp(cameraPitch - mouseDelta.y * mouseSensitivity, minimumPitch, maximumPitch);
    }

    private void HandleKeyboardRotation()
    {
        float rotationInput = GetKeyboardRotationInput();
        if (!Mathf.Approximately(rotationInput, 0f))
            yaw += rotationInput * keyboardTurnSpeed * Time.deltaTime;
    }

    private void ApplyRotation()
    {
        yaw = Mathf.Repeat(yaw, 360f);
        if (cameraIsSelf)
        {
            // Rotate in place around the camera's own position (never around a parent pivot).
            transform.rotation = Quaternion.Euler(cameraPitch, yaw, 0f);
        }
        else
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (playerCamera != null)
                playerCamera.transform.localRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
        }
    }

    private void StopMouseLook()
    {
        isLooking = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // ------------------------------------------------------------------ walk
    private void HandleMovement()
    {
        if (characterController == null || !characterController.enabled)
            return;

        Vector2 input = GetMovementInput();

        // Walk on the floor plane using only the heading (looking up/down never changes the height).
        Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
        Vector3 wish = heading * new Vector3(input.x, 0f, input.y);
        wish = Vector3.ClampMagnitude(wish, 1f) * moveSpeed;

        float k = 1f - Mathf.Exp(-moveAcceleration * Time.deltaTime);
        planarVelocity = Vector3.Lerp(planarVelocity, wish, k);
        if (input.sqrMagnitude < 0.0001f && planarVelocity.sqrMagnitude < 0.0004f)
            planarVelocity = Vector3.zero;

        bool useGravity = enableGravity && gravity != 0f && !lockHeight;
        if (useGravity)
        {
            if (characterController.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;
        }
        else verticalVelocity = 0f;

        Vector3 motion = planarVelocity;
        motion.y = verticalVelocity;

        // Only call Move when actually moving: Move() also pushes the capsule out of any collider that
        // overlaps it (e.g. an animated tool passing in front of the camera), which made the view jump up.
        if (motion.sqrMagnitude > 0.000001f)
            characterController.Move(motion * Time.deltaTime);

        if (lockHeight && Mathf.Abs(transform.position.y - lockedY) > 0.0001f)
        {
            Vector3 p = transform.position; p.y = lockedY;
            characterController.enabled = false;
            transform.position = p;
            characterController.enabled = true;
        }

        ClampToBounds();
    }

    private void ClampToBounds()
    {
        if (!clampToBounds) return;
        Vector3 p = transform.position;
        float x = Mathf.Clamp(p.x, Mathf.Min(minBoundsXZ.x, maxBoundsXZ.x), Mathf.Max(minBoundsXZ.x, maxBoundsXZ.x));
        float z = Mathf.Clamp(p.z, Mathf.Min(minBoundsXZ.y, maxBoundsXZ.y), Mathf.Max(minBoundsXZ.y, maxBoundsXZ.y));
        if (Mathf.Approximately(x, p.x) && Mathf.Approximately(z, p.z)) return;

        if (!Mathf.Approximately(x, p.x)) planarVelocity.x = 0f;
        if (!Mathf.Approximately(z, p.z)) planarVelocity.z = 0f;
        p.x = x; p.z = z;
        characterController.enabled = false;
        transform.position = p;
        characterController.enabled = true;
    }

    private void HandleZoom()
    {
        if (playerCamera == null)
            return;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;   // scrolling a UI panel must not zoom

        float scroll = GetScrollInput();
        if (Mathf.Approximately(scroll, 0f))
            return;

        playerCamera.fieldOfView = Mathf.Clamp(playerCamera.fieldOfView - scroll * zoomSpeed, minimumFieldOfView, maximumFieldOfView);
    }

    // ------------------------------------------------------------------ camera position change (fade)
    public void CameraPosChange(Transform cameraTarget)
    {
        if (Forward() != null) { Forward().CameraPosChange(cameraTarget); return; }

        if (cameraTarget == null)
        {
            Debug.LogWarning("CameraPosChange: Camera target is not assigned.");
            return;
        }

        if (isCameraChanging)
            return;

        StartCoroutine(CameraPosChangeRoutine(cameraTarget));
    }

    private IEnumerator CameraPosChangeRoutine(Transform cameraTarget)
    {
        isCameraChanging = true;
        StopMouseLook();

        if (fadeCanvasGroup != null)
        {
            fadeCanvasGroup.blocksRaycasts = true;
            yield return FadeCanvas(fadeCanvasGroup.alpha, 1f, fadeOutDuration);
        }

        if (blackScreenDuration > 0f)
            yield return new WaitForSecondsRealtime(blackScreenDuration);

        MoveCameraExactlyToTarget(cameraTarget);

        yield return null;

        if (fadeCanvasGroup != null)
        {
            yield return FadeCanvas(1f, 0f, fadeInDuration);
            fadeCanvasGroup.blocksRaycasts = false;
        }

        verticalVelocity = 0f;
        isCameraChanging = false;
    }

    private void MoveCameraExactlyToTarget(Transform target)
    {
        if (target == null)
        {
            Debug.LogWarning("Camera position target is not assigned.");
            return;
        }

        bool controllerWasEnabled = characterController != null && characterController.enabled;
        if (controllerWasEnabled) characterController.enabled = false;

        transform.SetPositionAndRotation(target.position, target.rotation);

        if (controllerWasEnabled) characterController.enabled = true;

        SyncFromTransform();
    }

    private IEnumerator FadeCanvas(float startAlpha, float targetAlpha, float duration)
    {
        if (fadeCanvasGroup == null)
            yield break;

        if (duration <= 0f)
        {
            fadeCanvasGroup.alpha = targetAlpha;
            yield break;
        }

        float elapsedTime = 0f;
        while (elapsedTime < duration)
        {
            elapsedTime += Time.unscaledDeltaTime;
            fadeCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(elapsedTime / duration));
            yield return null;
        }
        fadeCanvasGroup.alpha = targetAlpha;
    }

    // ------------------------------------------------------------------ input
    private Vector2 GetMovementInput()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null)
            return Vector2.zero;

        float horizontal = 0f;
        float vertical = 0f;
        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) horizontal -= 1f;
        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) horizontal += 1f;
        if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) vertical += 1f;
        if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) vertical -= 1f;
        return Vector2.ClampMagnitude(new Vector2(horizontal, vertical), 1f);
#else
        return Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
#endif
    }

    private float GetKeyboardRotationInput()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null)
            return 0f;
        float rotation = 0f;
        if (Keyboard.current.qKey.isPressed) rotation -= 1f;
        if (Keyboard.current.eKey.isPressed) rotation += 1f;
        return rotation;
#else
        float rotation = 0f;
        if (Input.GetKey(KeyCode.Q)) rotation -= 1f;
        if (Input.GetKey(KeyCode.E)) rotation += 1f;
        return rotation;
#endif
    }

    private Vector2 GetMouseDelta()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current == null)
            return Vector2.zero;
        return Mouse.current.delta.ReadValue();
#else
        // legacy axes are ~1/20 of a pixel delta: scale so mouseSensitivity feels the same
        return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 20f;
#endif
    }

    private float GetScrollInput()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current == null)
            return 0f;
        return Mouse.current.scroll.ReadValue().y / 120f;
#else
        return Input.mouseScrollDelta.y;
#endif
    }

    private Vector2 GetPointerPosition()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current == null)
            return Vector2.zero;
        return Mouse.current.position.ReadValue();
#else
        return Input.mousePosition;
#endif
    }

    private bool LeftMousePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    private bool RightMousePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(1);
#endif
    }

    private bool RightMouseReleasedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.rightButton.wasReleasedThisFrame;
#else
        return Input.GetMouseButtonUp(1);
#endif
    }

    private bool RightMouseHeld()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.rightButton.isPressed;
#else
        return Input.GetMouseButton(1);
#endif
    }

    private static float NormalizeAngle(float angle)
    {
        angle = Mathf.Repeat(angle + 180f, 360f) - 180f;
        return angle;
    }

    // ------------------------------------------------------------------ interaction (unchanged behaviour)
    private void HandleInteractionRaycast()
    {
        if (playerCamera == null || isLooking)
            return;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            ClearHover();
            return;
        }

        Ray ray = playerCamera.ScreenPointToRay(GetPointerPosition());
        RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance, interactableLayer, QueryTriggerInteraction.Collide);

        PotRedressing.SequencerInteractable targetItem = null;
        InteractiveSequenceToolkit.Core.InteractableItem targetPPE = null;   // PPE scene items (WorkflowSequenceManager)

        if (hits != null && hits.Length > 0)
        {
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            // Prefer the nearest ACTIVE interactable along the ray, so an inactive one in front (an already opened
            // hood, a neighbouring pot's hood ...) can no longer block the item that is the current step.
            PotRedressing.SequencerInteractable nearestActive = null;
            for (int i = 0; i < hits.Length && nearestActive == null; i++)
            {
                var c = hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform)) continue;
                foreach (var cand in c.GetComponentsInParent<PotRedressing.SequencerInteractable>())
                    if (cand.isCurrentlyActive) { nearestActive = cand; break; }
            }

            for (int i = 0; i < hits.Length; i++)
            {
                var hitCollider = hits[i].collider;
                if (hitCollider == null || hitCollider.transform.IsChildOf(transform))
                    continue;

                if (nearestActive != null) { targetItem = nearestActive; break; }

                var item = hitCollider.GetComponentInParent<PotRedressing.SequencerInteractable>();
                if (item != null && !item.isCurrentlyActive)
                {
                    // one object can carry several interactables (e.g. the hood: open + close): use the one that is active now
                    foreach (var other in hitCollider.GetComponentsInParent<PotRedressing.SequencerInteractable>())
                        if (other.isCurrentlyActive) { item = other; break; }
                }
                if (item != null)
                {
                    targetItem = item;
                    break;
                }

                var ppe = hitCollider.GetComponentInParent<InteractiveSequenceToolkit.Core.InteractableItem>();
                if (ppe != null && !ppe.IsInteracted)
                {
                    targetPPE = ppe;
                    break;
                }
            }
        }

        if (targetItem != null)
        {
            ClearPPEHover();
            if (currentHoveredInteractable != targetItem)
            {
                if (currentHoveredInteractable != null) currentHoveredInteractable.SetHovered(false);
                currentHoveredInteractable = null;
                currentHoveredInteractable = targetItem;
                currentHoveredInteractable.SetHovered(true);
            }

            if (LeftMousePressedThisFrame())
            {
                targetItem.Interact();
                ClearHover();
            }
        }
        else if (targetPPE != null)
        {
            if (currentHoveredInteractable != null) { currentHoveredInteractable.SetHovered(false); currentHoveredInteractable = null; }
            if (currentHoveredPPE != targetPPE)
            {
                ClearPPEHover();
                currentHoveredPPE = targetPPE;
                currentHoveredPPE.SetHover(true);
            }

            if (LeftMousePressedThisFrame())
            {
                var manager = InteractiveSequenceToolkit.Core.WorkflowSequenceManager.Instance;
                if (manager == null || manager.CanInteractWith(targetPPE))
                {
                    targetPPE.Interact();
                    ClearPPEHover();
                }
                else
                {
                    // wrong or out-of-order PPE item: red flash + "wrong" voice + warning text
                    targetPPE.TriggerWrongFeedback();
                }
            }
        }
        else
        {
            ClearHover();
        }
    }

    private InteractiveSequenceToolkit.Core.InteractableItem currentHoveredPPE;

    private void ClearPPEHover()
    {
        if (currentHoveredPPE != null)
        {
            currentHoveredPPE.SetHover(false);
            currentHoveredPPE = null;
        }
    }

    private void ClearHover()
    {
        if (currentHoveredInteractable != null)
        {
            currentHoveredInteractable.SetHovered(false);
            currentHoveredInteractable = null;
        }
        if (currentHoveredPPE != null)
        {
            currentHoveredPPE.SetHover(false);
            currentHoveredPPE = null;
        }
    }

    private void OnDisable()
    {
        if (isDuplicate) return;
        StopMouseLook();
        ClearHover();
        if (Active == this) Active = null;
    }
}
