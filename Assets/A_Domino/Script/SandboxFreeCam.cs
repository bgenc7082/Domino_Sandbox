using UnityEngine;
using UnityEngine.InputSystem;

public class SandboxFreeCam : MonoBehaviour
{
    [Header("Input Actions")]
    [SerializeField] private InputActionReference moveAction;            // Vector2
    [SerializeField] private InputActionReference lookAction;            // Vector2 (Mouse Delta)
    [SerializeField] private InputActionReference upAction;              // Button (Space)
    [SerializeField] private InputActionReference downAction;            // Button (Ctrl)
    [SerializeField] private InputActionReference fastMoveAction;        // Button (Shift)
    [SerializeField] private InputActionReference holdRightMouseAction;  // Button (RMB)
    [SerializeField] private InputActionReference holdMiddleMouseAction; // Button (MMB)
    [SerializeField] private InputActionReference scrollAction;          // Vector2 (Mouse Scroll)
    [SerializeField] private InputActionReference toggleTopDownAction;   // Button (Tab)

    [Header("Normal Move")]
    [SerializeField] private float baseMoveSpeed = 8f;
    [SerializeField] private float speedMin = 2f;
    [SerializeField] private float speedMax = 40f;
    [SerializeField] private float scrollSpeedStep = 2f;
    [SerializeField] private float sprintMultiplier = 2.5f;
    [SerializeField] private float acceleration = 10f;
    [SerializeField] private float verticalSpeedMultiplier = 0.8f;

    [Header("Look")]
    [SerializeField] private float lookSensitivity = 0.12f;
    [SerializeField] private float lookSmoothness = 14f;
    [SerializeField] private bool invertY = false;

    [Header("Pan")]
    [SerializeField] private float middleMousePanSpeed = 0.03f;
    [SerializeField] private float topDownPanSpeed = 0.05f;

    [Header("Top Down Mode")]
    [SerializeField] private bool useOrthographicInTopDown = true;
    [SerializeField] private float topDownHeight = 25f;
    [SerializeField] private float topDownOrthoSize = 10f;
    [SerializeField] private float topDownMoveSpeed = 12f;
    [SerializeField] private float topDownScrollZoomSpeed = 1.5f;
    [SerializeField] private float topDownMinOrthoSize = 3f;
    [SerializeField] private float topDownMaxOrthoSize = 40f;

    [Header("Rules")]
    [SerializeField] private bool requireRightMouseHold = true;
    [SerializeField] private bool lockCursorWhileControlling = true;
    [SerializeField] private GameObject blockWhenPanelOpen;

    private float pitch;
    private float yaw;

    private Vector3 currentVelocity;
    private Vector2 smoothedLookDelta;
    private float currentMoveSpeed;

    private Camera cachedCamera;

    private bool isTopDownMode;
    private Vector3 savedNormalPosition;
    private Quaternion savedNormalRotation;
    private bool savedNormalOrthographic;
    private float savedNormalOrthoSize;

    private void OnEnable()
    {
        EnableAction(moveAction);
        EnableAction(lookAction);
        EnableAction(upAction);
        EnableAction(downAction);
        EnableAction(fastMoveAction);
        EnableAction(holdRightMouseAction);
        EnableAction(holdMiddleMouseAction);
        EnableAction(scrollAction);
        EnableAction(toggleTopDownAction);
    }

    private void OnDisable()
    {
        DisableAction(moveAction);
        DisableAction(lookAction);
        DisableAction(upAction);
        DisableAction(downAction);
        DisableAction(fastMoveAction);
        DisableAction(holdRightMouseAction);
        DisableAction(holdMiddleMouseAction);
        DisableAction(scrollAction);
        DisableAction(toggleTopDownAction);

        UnlockCursor();
    }

    private void Start()
    {
        Vector3 euler = transform.rotation.eulerAngles;
        pitch = NormalizeAngle(euler.x);
        yaw = NormalizeAngle(euler.y);
        currentMoveSpeed = baseMoveSpeed;

        cachedCamera = GetComponent<Camera>();
        if (cachedCamera == null)
            cachedCamera = Camera.main;
    }

    private void Update()
    {
        HandleTopDownToggle();

        bool blockedByUI = blockWhenPanelOpen != null && blockWhenPanelOpen.activeSelf;
        bool isRmbHeld = IsPressed(holdRightMouseAction);
        bool isMmbHeld = IsPressed(holdMiddleMouseAction);

        if (isTopDownMode)
        {
            HandleTopDownScrollZoom();

            if (isMmbHeld && !blockedByUI)
            {
                UnlockCursor();
                HandleTopDownPan();
                return;
            }

            HandleTopDownKeyboardMove(blockedByUI);
            UnlockCursor();
            return;
        }

        HandleSpeedScroll();

        bool canRotate = (!requireRightMouseHold || isRmbHeld) && !blockedByUI;

        if (isMmbHeld && !blockedByUI)
        {
            UnlockCursor();
            HandleNormalPan();
            return;
        }

        if (lockCursorWhileControlling)
        {
            if (canRotate) LockCursor();
            else UnlockCursor();
        }

        if (!canRotate)
        {
            currentVelocity = Vector3.Lerp(currentVelocity, Vector3.zero, acceleration * Time.deltaTime);
            return;
        }

        HandleLook();
        HandleMove();
    }

    private void HandleTopDownToggle()
    {
        if (!WasPressedThisFrame(toggleTopDownAction))
            return;

        if (!isTopDownMode)
            EnterTopDownMode();
        else
            ExitTopDownMode();
    }

    private void EnterTopDownMode()
    {
        if (cachedCamera == null)
            return;

        savedNormalPosition = transform.position;
        savedNormalRotation = transform.rotation;
        savedNormalOrthographic = cachedCamera.orthographic;
        savedNormalOrthoSize = cachedCamera.orthographicSize;

        Vector3 topPos = transform.position;
        topPos.y = topDownHeight;
        transform.position = topPos;
        transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        cachedCamera.orthographic = useOrthographicInTopDown;
        if (useOrthographicInTopDown)
            cachedCamera.orthographicSize = topDownOrthoSize;

        isTopDownMode = true;
        currentVelocity = Vector3.zero;
    }

    private void ExitTopDownMode()
    {
        if (cachedCamera == null)
            return;

        transform.position = savedNormalPosition;
        transform.rotation = savedNormalRotation;

        cachedCamera.orthographic = savedNormalOrthographic;
        cachedCamera.orthographicSize = savedNormalOrthoSize;

        Vector3 euler = transform.rotation.eulerAngles;
        pitch = NormalizeAngle(euler.x);
        yaw = NormalizeAngle(euler.y);

        isTopDownMode = false;
        currentVelocity = Vector3.zero;
    }

    private void HandleSpeedScroll()
    {
        if (scrollAction == null || scrollAction.action == null)
            return;

        try
        {
            Vector2 scroll = scrollAction.action.ReadValue<Vector2>();

            if (Mathf.Abs(scroll.y) > 0.001f)
            {
                currentMoveSpeed += Mathf.Sign(scroll.y) * scrollSpeedStep;
                currentMoveSpeed = Mathf.Clamp(currentMoveSpeed, speedMin, speedMax);
            }
        }
        catch (System.InvalidOperationException)
        {
            Debug.LogWarning("[SandboxFreeCam] scrollAction yanlýþ baðlanmýþ. Mouse Scroll (Vector2) bekleniyor.");
        }
    }

    private void HandleTopDownScrollZoom()
    {
        if (scrollAction == null || scrollAction.action == null || cachedCamera == null)
            return;

        try
        {
            Vector2 scroll = scrollAction.action.ReadValue<Vector2>();

            if (Mathf.Abs(scroll.y) <= 0.001f)
                return;

            if (cachedCamera.orthographic)
            {
                cachedCamera.orthographicSize -= Mathf.Sign(scroll.y) * topDownScrollZoomSpeed;
                cachedCamera.orthographicSize = Mathf.Clamp(cachedCamera.orthographicSize, topDownMinOrthoSize, topDownMaxOrthoSize);
            }
            else
            {
                Vector3 pos = transform.position;
                pos += Vector3.down * Mathf.Sign(scroll.y) * 2f;
                pos.y = Mathf.Max(5f, pos.y);
                transform.position = pos;
            }
        }
        catch (System.InvalidOperationException)
        {
            Debug.LogWarning("[SandboxFreeCam] scrollAction yanlýþ baðlanmýþ. Mouse Scroll (Vector2) bekleniyor.");
        }
    }

    private void HandleLook()
    {
        if (lookAction == null || lookAction.action == null)
            return;

        Vector2 rawLook = lookAction.action.ReadValue<Vector2>();
        smoothedLookDelta = Vector2.Lerp(smoothedLookDelta, rawLook, lookSmoothness * Time.deltaTime);

        yaw += smoothedLookDelta.x * lookSensitivity;

        float yDelta = smoothedLookDelta.y * lookSensitivity;
        pitch += invertY ? yDelta : -yDelta;
        pitch = Mathf.Clamp(pitch, -89f, 89f);

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private void HandleMove()
    {
        Vector2 moveInput = moveAction != null && moveAction.action != null
            ? moveAction.action.ReadValue<Vector2>()
            : Vector2.zero;

        float verticalInput = 0f;
        if (IsPressed(upAction)) verticalInput += 1f;
        if (IsPressed(downAction)) verticalInput -= 1f;

        float moveSpeed = currentMoveSpeed;
        if (IsPressed(fastMoveAction))
            moveSpeed *= sprintMultiplier;

        Vector3 desiredVelocity =
            (transform.forward * moveInput.y +
             transform.right * moveInput.x) * moveSpeed +
            (Vector3.up * verticalInput * moveSpeed * verticalSpeedMultiplier);

        currentVelocity = Vector3.Lerp(currentVelocity, desiredVelocity, acceleration * Time.deltaTime);
        transform.position += currentVelocity * Time.deltaTime;
    }

    private void HandleNormalPan()
    {
        if (lookAction == null || lookAction.action == null)
            return;

        Vector2 delta = lookAction.action.ReadValue<Vector2>();

        Vector3 move =
            (-transform.right * delta.x + -transform.up * delta.y) * middleMousePanSpeed;

        transform.position += move;
    }

    private void HandleTopDownPan()
    {
        if (lookAction == null || lookAction.action == null)
            return;

        Vector2 delta = lookAction.action.ReadValue<Vector2>();

        Vector3 move =
            (-Vector3.right * delta.x + -Vector3.forward * delta.y) * topDownPanSpeed;

        transform.position += move;
    }

    private void HandleTopDownKeyboardMove(bool blockedByUI)
    {
        if (blockedByUI)
            return;

        Vector2 moveInput = moveAction != null && moveAction.action != null
            ? moveAction.action.ReadValue<Vector2>()
            : Vector2.zero;

        float moveSpeed = topDownMoveSpeed;
        if (IsPressed(fastMoveAction))
            moveSpeed *= sprintMultiplier;

        Vector3 desiredMove =
            (Vector3.forward * moveInput.y + Vector3.right * moveInput.x) * moveSpeed;

        transform.position += desiredMove * Time.deltaTime;
    }

    private static void EnableAction(InputActionReference actionRef)
    {
        actionRef?.action?.Enable();
    }

    private static void DisableAction(InputActionReference actionRef)
    {
        actionRef?.action?.Disable();
    }

    private static bool IsPressed(InputActionReference actionRef)
    {
        return actionRef != null &&
               actionRef.action != null &&
               actionRef.action.IsPressed();
    }

    private static bool WasPressedThisFrame(InputActionReference actionRef)
    {
        return actionRef != null &&
               actionRef.action != null &&
               actionRef.action.WasPressedThisFrame();
    }

    private static float NormalizeAngle(float angle)
    {
        while (angle > 180f) angle -= 360f;
        while (angle < -180f) angle += 360f;
        return angle;
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}