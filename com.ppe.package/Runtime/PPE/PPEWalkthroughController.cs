using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using InteractiveSequenceToolkit.Core;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AluminiumPlant.PPE
{
    [RequireComponent(typeof(CharacterController))]
    public class PPEWalkthroughController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera playerCamera;

        [Header("Movement")]
        [SerializeField] private float moveSpeed = 3.5f;
        [SerializeField] private float gravity = 0f;
        [SerializeField] private bool enableGravity = false;
        [SerializeField] private float keyboardTurnSpeed = 90f;

        [Header("Right Mouse Look")]
        [SerializeField] private float mouseSensitivity = 0.15f;
        [SerializeField] private float minimumPitch = -80f;
        [SerializeField] private float maximumPitch = 80f;

        [Header("Scroll Zoom")]
        [SerializeField] private float zoomSpeed = 2f;
        [SerializeField] private float minimumFieldOfView = 30f;
        [SerializeField] private float maximumFieldOfView = 75f;

        [Header("Interaction Settings")]
        [SerializeField] private float interactionDistance = 15f;
        [SerializeField] private LayerMask interactableLayer = ~0;

        [Header("Walkthrough")]
        [Tooltip("OFF (default): movement / look / zoom are done by WalkthroughController on the same object; " +
                 "this component only keeps the PPE item interaction, the onboarding lock and the room boundaries.")]
        [SerializeField] private bool driveMovementAndLook = false;

        [Header("Room Boundaries")]
        [SerializeField] private bool clampToRoomBounds = true;
        [SerializeField] private Vector2 minBoundsXZ = new Vector2(0.50f, 1.00f);
        [SerializeField] private Vector2 maxBoundsXZ = new Vector2(6.00f, 6.00f);

        private CharacterController characterController;
        private float verticalVelocity;
        private float cameraPitch;
        private bool isLooking;
        private bool isMovementLocked = false;
        private InteractableItem currentHoveredItem;

        public bool IsMovementLocked
        {
            get { return isMovementLocked; }
            set
            {
                isMovementLocked = value;
                // Lock the WalkthroughController that actually drives the player (this Player may be disabled
                // when the scene uses the System / Main Camera rig).
                var walkthrough = GetComponent<WalkthroughController>();
                if (walkthrough == null || !walkthrough.isActiveAndEnabled) walkthrough = WalkthroughController.Active;
                if (walkthrough != null) walkthrough.IsMovementLocked = value;
                if (isMovementLocked)
                {
                    StopMouseLook();
                    ClearHover();
                }
            }
        }

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();

            if (playerCamera == null)
                playerCamera = GetComponentInChildren<Camera>();

            if (playerCamera != null)
                cameraPitch = NormalizeAngle(playerCamera.transform.localEulerAngles.x);

            // Set player and all children to Ignore Raycast layer (Layer 2) so raycasts never collide with player
            SetLayerRecursively(gameObject, 2);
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

        private void Update()
        {
            if (isMovementLocked)
                return;

            if (!driveMovementAndLook && GetComponent<WalkthroughController>() != null)
            {
                // WalkthroughController moves the player; keep only PPE interaction + room bounds here.
                ClampToRoomBounds();
                if (!RightMouseHeld()) HandleInteractionRaycast(); else ClearHover();
                return;
            }

            HandleRightMouseLook();
            HandleMovement();
            HandleKeyboardRotation();
            HandleZoom();
            HandleInteractionRaycast();
        }

        private void HandleRightMouseLook()
        {
            if (RightMousePressedThisFrame())
            {
                isLooking = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                ClearHover();
            }

            if (RightMouseReleasedThisFrame())
            {
                StopMouseLook();
            }

            if (!isLooking || playerCamera == null)
                return;

            Vector2 mouseDelta = GetMouseDelta();
            float mouseX = mouseDelta.x * mouseSensitivity;
            float mouseY = mouseDelta.y * mouseSensitivity;

            // Horizontal drag rotates the player
            transform.Rotate(Vector3.up, mouseX, Space.World);

            // Vertical drag rotates only camera
            cameraPitch -= mouseY;
            cameraPitch = Mathf.Clamp(cameraPitch, minimumPitch, maximumPitch);

            playerCamera.transform.localRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
        }

        public void StopMouseLook()
        {
            isLooking = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void HandleMovement()
        {
            if (characterController == null || !characterController.enabled)
                return;

            Vector2 movementInput = GetMovementInput();
            Vector3 direction = transform.right * movementInput.x + transform.forward * movementInput.y;
            direction = Vector3.ClampMagnitude(direction, 1f);

            if (enableGravity && gravity != 0f)
            {
                if (characterController.isGrounded && verticalVelocity < 0f)
                {
                    verticalVelocity = -2f;
                }
                verticalVelocity += gravity * Time.deltaTime;
            }
            else
            {
                verticalVelocity = 0f;
            }

            Vector3 velocity = direction * moveSpeed;
            velocity.y = verticalVelocity;

            characterController.Move(velocity * Time.deltaTime);
            if (clampToRoomBounds)
            {
                Vector3 pos = transform.position;
                float clampedX = Mathf.Clamp(pos.x, minBoundsXZ.x, maxBoundsXZ.x);
                float clampedZ = Mathf.Clamp(pos.z, minBoundsXZ.y, maxBoundsXZ.y);
                if (clampedX != pos.x || clampedZ != pos.z || pos.y < 0f)
                {
                    pos.x = clampedX;
                    pos.z = clampedZ;
                    if (pos.y < 0f) pos.y = 0f;
                    characterController.enabled = false;
                    transform.position = pos;
                    characterController.enabled = true;
                }
            }
        }

        private void ClampToRoomBounds()
        {
            if (!clampToRoomBounds || characterController == null) return;
            Vector3 pos = transform.position;
            float clampedX = Mathf.Clamp(pos.x, minBoundsXZ.x, maxBoundsXZ.x);
            float clampedZ = Mathf.Clamp(pos.z, minBoundsXZ.y, maxBoundsXZ.y);
            if (clampedX != pos.x || clampedZ != pos.z)
            {
                pos.x = clampedX; pos.z = clampedZ;
                bool en = characterController.enabled;
                characterController.enabled = false;
                transform.position = pos;
                characterController.enabled = en;
            }
        }

        private bool RightMouseHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.rightButton.isPressed;
#else
            return Input.GetMouseButton(1);
#endif
        }

        private void HandleKeyboardRotation()
        {
            float rotationInput = GetKeyboardRotationInput();
            if (Mathf.Approximately(rotationInput, 0f))
                return;

            transform.Rotate(Vector3.up, rotationInput * keyboardTurnSpeed * Time.deltaTime, Space.World);
        }

        private void HandleZoom()
        {
            if (playerCamera == null)
                return;

            float scroll = GetScrollInput();
            if (Mathf.Approximately(scroll, 0f))
                return;

            playerCamera.fieldOfView = Mathf.Clamp(
                playerCamera.fieldOfView - scroll * zoomSpeed,
                minimumFieldOfView,
                maximumFieldOfView
            );
        }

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
            RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance, interactableLayer, QueryTriggerInteraction.Ignore);

            InteractableItem targetItem = null;

            if (hits != null && hits.Length > 0)
            {
                // Sort hits by distance ascending
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                for (int i = 0; i < hits.Length; i++)
                {
                    var hitCollider = hits[i].collider;
                    if (hitCollider == null || hitCollider.transform.IsChildOf(transform))
                        continue;

                    var item = hitCollider.GetComponentInParent<InteractableItem>();
                    if (item != null && !item.IsInteracted)
                    {
                        targetItem = item;
                        break;
                    }
                }
            }

            if (targetItem != null)
            {
                if (currentHoveredItem != targetItem)
                {
                    ClearHover();
                    currentHoveredItem = targetItem;
                    currentHoveredItem.SetHover(true);
                }

                if (LeftMousePressedThisFrame())
                {
                    if (WorkflowSequenceManager.Instance == null || WorkflowSequenceManager.Instance.CanInteractWith(targetItem))
                    {
                        targetItem.Interact();
                        ClearHover();
                    }
                    else
                    {
                        // Wrong or out-of-order item clicked (e.g. wrong helmet, out-of-order PPE)
                        targetItem.TriggerWrongFeedback();
                    }
                }
            }
            else
            {
                ClearHover();
            }
        }

        private void ClearHover()
        {
            if (currentHoveredItem != null)
            {
                currentHoveredItem.SetHover(false);
                currentHoveredItem = null;
            }
        }

        private Vector2 GetMovementInput()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null)
                return Vector2.zero;

            float horizontal = 0f;
            float vertical = 0f;

            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed)
                horizontal -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed)
                horizontal += 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed)
                vertical += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed)
                vertical -= 1f;

            return Vector2.ClampMagnitude(new Vector2(horizontal, vertical), 1f);
#else
            return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
        }

        private float GetKeyboardRotationInput()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null)
                return 0f;

            float rotation = 0f;
            if (Keyboard.current.qKey.isPressed)
                rotation -= 1f;
            if (Keyboard.current.eKey.isPressed)
                rotation += 1f;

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
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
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

        private float NormalizeAngle(float angle)
        {
            if (angle > 180f)
                angle -= 360f;
            return angle;
        }

        private void OnDisable()
        {
            StopMouseLook();
            ClearHover();
        }
    }
}
