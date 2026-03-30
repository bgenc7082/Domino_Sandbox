using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

public class DominoSandboxBuilder : MonoBehaviour
{
    [System.Serializable]
    public class PlaceableDefinition
    {
        public string id;
        public GameObject prefab;

        [Header("Materials")]
        public Material baseMaterial;
        public Material previewMaterial;

        [Header("Behavior")]
        public bool supportsColorOverride = true;
        public bool includeInDominoChain = true;
    }

    private class PlacedObjectData
    {
        public GameObject root;
        public int definitionIndex;
        public Color placedColor = Color.white;
    }

    [System.Serializable]
    private struct PlacedObjectSnapshot
    {
        public int definitionIndex;
        public Vector3 position;
        public Quaternion rotation;
        public Color color;
    }

    private class PathSegmentData
    {
        public Vector3 start;
        public Vector3 end;
        public int definitionIndex;
        public Color color;
        public bool sidewaysOnX;
        public float yawAtBuildTime;
        public readonly List<GameObject> spawnedObjects = new List<GameObject>();
    }

    private struct PathBuildSettings
    {
        public int definitionIndex;
        public Color color;
        public bool sidewaysOnX;
        public float yaw;
    }

    [Header("References")]
    [SerializeField] private Camera buildCamera;

    [Header("Placeables")]
    [SerializeField] private List<PlaceableDefinition> placeables = new List<PlaceableDefinition>();
    [SerializeField] private int selectedPlaceableIndex = 0;

    [Header("Input Actions")]
    [SerializeField] private InputActionReference pointAction;
    [SerializeField] private InputActionReference rotateLeftAction;
    [SerializeField] private InputActionReference rotateRightAction;
    [SerializeField] private InputActionReference placeAction;
    [SerializeField] private InputActionReference toggleStartPanelAction;
    [SerializeField] private InputActionReference holdRightMouseAction;
    [SerializeField] private InputActionReference holdMiddleMouseAction;
    [SerializeField] private InputActionReference toggleEraseModeAction;
    [SerializeField] private InputActionReference resetSnapshotAction;

    [Header("Placement")]
    [SerializeField] private LayerMask placementMask = ~0;
    [SerializeField] private float maxRayDistance = 500f;
    [SerializeField] private float surfaceOffset = 0.0001f;

    [Header("Placement Orientation")]
    [SerializeField] private bool placeSidewaysOnX = false;
    [SerializeField] private float sidewaysXAngle = 90f;

    [Header("Placement Pivot")]
    [SerializeField] private bool allowCornerPivotEditing = true;
    [SerializeField] private float pivotAdjustWorldThreshold = 0.03f;
    [SerializeField] private bool drawPivotDebug = false;
    [SerializeField] private GameObject placementPivotIndicatorPrefab;
    [SerializeField] private Vector3 placementPivotIndicatorRotationOffset = Vector3.zero;
    [SerializeField] private Vector3 placementPivotIndicatorPositionOffset = Vector3.up * 0.005f;

    [Header("Magnet Mode")]
    [SerializeField] private bool magnetModeEnabled = true;
    [SerializeField] private float magnetSnapRadius = 0.35f;
    [SerializeField] private float magnetGridSize = 1f;
    [SerializeField] private float magnetGridLineSnapThreshold = 0.2f;
    [SerializeField] private float magnetSurfaceContactOffset = 0.00005f;
    [SerializeField] private GameObject magnetModeOnText;
    [SerializeField] private GameObject magnetModeOffText;

    [Header("Prefab Rotation Fix")]
    [SerializeField] private Vector3 prefabRotationOffset = Vector3.zero;

    [Header("Rotation")]
    [SerializeField] private float rotationStep = 15f;
    [SerializeField] private float heldRotateDelay = 0.22f;
    [SerializeField] private float heldRotateTotalStep = 90f;

    [Header("Erase Mode")]
    [SerializeField] private LayerMask eraseMask = ~0;
    [SerializeField] private bool allowEraseWhileHoldingClick = true;

    [Header("Push Mode")]
    [SerializeField] private GameObject pushModeText;
    [SerializeField] private GameObject pushPointIndicator;
    [SerializeField] private LayerMask pushMask = ~0;
    [SerializeField] private float pushForce = 1.15f;
    [SerializeField] private float cameraDirectionWeight = 0.45f;
    [SerializeField] private float pushPointOffset = 0.015f;
    [SerializeField] private ForceMode pushForceMode = ForceMode.Impulse;

    [Header("Push Mode UI Toggle")]
    [SerializeField] private List<GameObject> uiObjectsToHideInPushMode = new List<GameObject>();

    [Header("Snapshot / Reset")]
    [SerializeField] private bool enableAutoSnapshot = true;
    [SerializeField] private float autoSnapshotInterval = 2f;
    [SerializeField] private bool saveSnapshotOnEveryBuildChange = false;
    [SerializeField] private float clearDestroyDelay = 0.01f;

    [Header("Color")]
    [SerializeField] private Color currentPlaceableColor = Color.white;
    [SerializeField] private string baseColorProperty = "_BaseColor";
    [SerializeField] private string colorPropertyFallback = "_Color";

    [Header("Path Mode")]
    [SerializeField] private bool isPathMode;
    [SerializeField] private float pathSurfaceYOffset = 0f;

    [Tooltip("0 ise spacingMultiplier ile domino derinliğinden hesaplanır. Manuel vermek istersen burada override et.")]
    [SerializeField] private float manualPathSpacing = 0f;

    [Tooltip("Domino uzun ekseninin kaç katı kadar ileri dizilsin. Genelde 0.55 - 0.72 iyi çalışır.")]
    [SerializeField] private float spacingMultiplier = 0.62f;

    [Tooltip("İki nokta arası çok kısa olsa bile minimum kaç domino spawn edilsin.")]
    [SerializeField] private int minimumPathDominoCount = 2;

    [Tooltip("Path yerleştirirken ilk ve son noktayı da kapsasın.")]
    [SerializeField] private bool includePathEndpoints = true;

    [Header("Path Preview")]
    [SerializeField] private bool showPathPreview = true;
    [SerializeField] private Color pathPreviewColor = new Color(0f, 1f, 1f, 0.35f);

    [Header("Path Mode Debug")]
    [SerializeField] private bool drawPathPoints = true;
    [SerializeField] private Color pathPointColor = Color.cyan;
    [SerializeField] private Color pathLineColor = Color.magenta;

    [Header("Smooth Path")]
    [SerializeField] private bool useSmoothSplinePath = true;
    [SerializeField, Range(4, 64)] private int splineSubdivisionsPerSegment = 12;
    [SerializeField, Range(0f, 1f)] private float cornerTangentStrength = 0.5f;
    [SerializeField, Range(0.1f, 2f)] private float maxTangentLengthScale = 0.75f;

    [Header("Corner Density")]
    [SerializeField] private bool useAdaptiveCornerDensity = true;
    [SerializeField, Range(1f, 25f)] private float maxDegreesPerDominoOnCurves = 7f;
    [SerializeField, Range(0.2f, 1f)] private float minimumCurveSpacingScale = 0.55f;
    [SerializeField, Range(0f, 0.5f)] private float interiorJointTrimScale = 0.18f;

    [Header("Debug")]
    [SerializeField] private bool debugLogs = false;
    [SerializeField] private bool drawRay = false;

    [Header("Render Optimization")]
    [SerializeField] private bool optimizePlacedRenderers = true;
    [SerializeField] private bool disablePlacedShadowCasting = true;
    [SerializeField] private bool disablePlacedReceiveShadows = true;
    [SerializeField] private bool disableLightProbes = true;
    [SerializeField] private bool disableReflectionProbes = true;
    [SerializeField] private bool disableMotionVectors = true;
    [SerializeField] private bool disableDynamicOcclusion = true;

    private GameObject previewInstance;
    private Renderer[] previewRenderers;
    private Collider[] previewColliders;
    private Rigidbody[] previewRigidbodies;
    private Material previewRuntimeMaterial;

    private float currentYaw;
    private bool canPlace;
    private Vector3 previewPosition;
    private Quaternion previewRotation;

    private bool hasCustomPlacementPivot;
    private Vector3 currentLocalPlacementPivot;
    private bool pivotAdjustHeldLastFrame;
    private Vector3 pivotAdjustReferenceHitPoint;
    private Vector3 previewPivotWorld;
    private Vector3 previewResolvedLocalPivot;
    private GameObject placementPivotIndicatorInstance;
    private Vector3 placementPivotIndicatorInitialScale = Vector3.one;
    private GameObject pushPointIndicatorInstance;
    private Vector3 pushPointIndicatorInitialScale = Vector3.one;
    private bool isMagnetMode;
    private float rotateLeftHoldStartTime = -1f;
    private float rotateRightHoldStartTime = -1f;
    private bool rotateLeftHoldBoostConsumed;
    private bool rotateRightHoldBoostConsumed;
    private bool pivotAdjustFreezeActive;
    private Vector3 pivotAdjustFrozenObjectPosition;

    private bool isEraseMode;
    private bool isPushMode;
    private bool chainPhysicsActivated;
    private bool isClearing;

    private bool snapshotDirty;
    private float nextAutoSnapshotTime;

    private readonly List<Vector3> pathPoints = new List<Vector3>();
    private readonly List<GameObject> currentPathObjects = new List<GameObject>();
    private readonly List<PathSegmentData> pathSegments = new List<PathSegmentData>();

    private readonly List<Vector3> pathPreviewPositions = new List<Vector3>();
    private readonly List<Quaternion> pathPreviewRotations = new List<Quaternion>();
    private readonly List<GameObject> pathPreviewGhosts = new List<GameObject>();

    private readonly List<PlacedObjectData> placedObjects = new List<PlacedObjectData>();
    private readonly List<PlacedObjectSnapshot> savedSnapshot = new List<PlacedObjectSnapshot>();

    private readonly Dictionary<string, Material> runtimeMaterialCache = new Dictionary<string, Material>();

    public int SelectedPlaceableIndex => selectedPlaceableIndex;
    public bool EraseModeActive => isEraseMode;
    public int PlacedObjectCount => placedObjects.Count;
    public bool PushModeActive => isPushMode;
    public bool HasSavedSnapshot => savedSnapshot.Count > 0;
    public bool PathModeActive => isPathMode;

    private void OnEnable()
    {
        EnableAction(pointAction);
        EnableAction(rotateLeftAction);
        EnableAction(rotateRightAction);
        EnableAction(placeAction);
        EnableAction(toggleStartPanelAction);
        EnableAction(holdRightMouseAction);
        EnableAction(holdMiddleMouseAction);
        EnableAction(toggleEraseModeAction);
        EnableAction(resetSnapshotAction);
    }

    private void OnDisable()
    {
        SetPlacementPivotIndicatorVisible(false);
        DisableAction(pointAction);
        DisableAction(rotateLeftAction);
        DisableAction(rotateRightAction);
        DisableAction(placeAction);
        DisableAction(toggleStartPanelAction);
        DisableAction(holdRightMouseAction);
        DisableAction(holdMiddleMouseAction);
        DisableAction(toggleEraseModeAction);
        DisableAction(resetSnapshotAction);
    }

    private void OnDestroy()
    {
        if (placementPivotIndicatorInstance != null)
            Destroy(placementPivotIndicatorInstance);

        if (pushPointIndicatorInstance != null)
            Destroy(pushPointIndicatorInstance);

        ClearRuntimeMaterialCache();
        ClearPathPreviewGhosts();
    }

    private void ClearRuntimeMaterialCache()
    {
        foreach (var kvp in runtimeMaterialCache)
        {
            if (kvp.Value != null)
                Destroy(kvp.Value);
        }

        runtimeMaterialCache.Clear();
    }

    private void Start()
    {
        if (buildCamera == null)
            buildCamera = Camera.main;

        if (buildCamera == null)
        {
            Debug.LogError("[DominoSandboxBuilder] Build camera yok.");
            enabled = false;
            return;
        }

        if (placeables == null || placeables.Count == 0)
        {
            Debug.LogError("[DominoSandboxBuilder] Hiç placeable tanımlanmamış.");
            enabled = false;
            return;
        }

        selectedPlaceableIndex = Mathf.Clamp(selectedPlaceableIndex, 0, placeables.Count - 1);

        if (!ValidatePlaceable(placeables[selectedPlaceableIndex], selectedPlaceableIndex))
        {
            enabled = false;
            return;
        }

        RebuildPreview();
        EnsurePlacementPivotIndicatorInstance();
        EnsurePushPointIndicatorInstance();
        RefreshPushModeVisuals();
        RefreshMagnetModeVisuals();

        snapshotDirty = true;
        nextAutoSnapshotTime = Time.time + autoSnapshotInterval;
        SaveSnapshotNow();
    }

    private void Update()
    {
        if (isClearing)
            return;

        HandleSnapshotResetInput();
        HandleAutoSnapshot();

        HandleMagnetModeToggle();
        HandlePushModeToggle();
        HandleEraseModeToggle();
        HandlePathModeShortcut();

        if (isPathMode)
        {
            SetPlacementPivotIndicatorVisible(false);
            HandleRotation();
            HandlePathMode();
            return;
        }

        if (isPushMode)
        {
            SetPlacementPivotIndicatorVisible(false);
            HandlePushMode();
            return;
        }

        if (isEraseMode)
        {
            SetPlacementPivotIndicatorVisible(false);
            HandleEraseMode();
            return;
        }

        HandlePlacementPivotAdjustment();
        HandleRotation();
        UpdatePreview();
        UpdatePlacementPivotIndicator();
        HandlePlacement();
    }

    private void ConfigurePlacedStaticBody(Rigidbody rb)
    {
        if (rb == null)
            return;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.None;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        rb.sleepThreshold = 0.02f;
        rb.detectCollisions = true;
    }

    private void ConfigureDynamicBody(Rigidbody rb)
    {
        if (rb == null)
            return;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.interpolation = RigidbodyInterpolation.None;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        rb.sleepThreshold = 0.02f;
        rb.detectCollisions = true;
    }

    private bool TryGetDominoMetrics(GameObject prefab, out float height, out float width, out float depth)
    {
        height = 1f;
        width = 0.2f;
        depth = 0.05f;

        if (prefab == null)
            return false;

        GameObject temp = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        temp.hideFlags = HideFlags.HideAndDontSave;

        Bounds bounds;
        bool found = false;

        Renderer[] renderers = temp.GetComponentsInChildren<Renderer>(true);
        if (renderers != null && renderers.Length > 0)
        {
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            found = true;
        }
        else
        {
            Collider[] colliders = temp.GetComponentsInChildren<Collider>(true);
            if (colliders != null && colliders.Length > 0)
            {
                bounds = colliders[0].bounds;
                for (int i = 1; i < colliders.Length; i++)
                    bounds.Encapsulate(colliders[i].bounds);

                found = true;
            }
            else
            {
                Destroy(temp);
                return false;
            }
        }

        Vector3 size = bounds.size;
        height = Mathf.Max(size.y, 0.02f);

        float horizontalA = Mathf.Max(size.x, 0.01f);
        float horizontalB = Mathf.Max(size.z, 0.01f);

        width = Mathf.Min(horizontalA, horizontalB);
        depth = Mathf.Max(horizontalA, horizontalB);

        Destroy(temp);
        return found;
    }

    private bool TryGetPlacementVerticalExtent(GameObject prefab, Quaternion rotation, out float halfHeight)
    {
        halfHeight = 0.5f;

        if (prefab == null)
            return false;

        GameObject temp = Instantiate(prefab, Vector3.zero, rotation);
        temp.hideFlags = HideFlags.HideAndDontSave;

        Bounds bounds;
        bool found = false;

        Renderer[] renderers = temp.GetComponentsInChildren<Renderer>(true);
        if (renderers != null && renderers.Length > 0)
        {
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            found = true;
        }
        else
        {
            Collider[] colliders = temp.GetComponentsInChildren<Collider>(true);
            if (colliders != null && colliders.Length > 0)
            {
                bounds = colliders[0].bounds;
                for (int i = 1; i < colliders.Length; i++)
                    bounds.Encapsulate(colliders[i].bounds);

                found = true;
            }
            else
            {
                Destroy(temp);
                return false;
            }
        }

        halfHeight = Mathf.Max(bounds.extents.y, 0.01f);
        Destroy(temp);
        return found;
    }

    public void ClearSceneAndForgetImmediately()
    {
        if (isClearing)
            return;

        savedSnapshot.Clear();
        snapshotDirty = false;
        chainPhysicsActivated = false;
        pathPoints.Clear();
        pathPreviewPositions.Clear();
        pathPreviewRotations.Clear();

        SetPushPointIndicatorVisible(false);

        ClearPathPreviewGhosts();
        ClearCurrentPlacedObjectsImmediate();
    }

    private bool ValidatePlaceable(PlaceableDefinition def, int index)
    {
        if (def == null)
        {
            Debug.LogError($"[DominoSandboxBuilder] Placeable tanımı null. Index: {index}");
            return false;
        }

        if (def.prefab == null)
        {
            Debug.LogError($"[DominoSandboxBuilder] Placeable prefab eksik. Index: {index}");
            return false;
        }

        if (def.previewMaterial == null)
        {
            Debug.LogError($"[DominoSandboxBuilder] Placeable preview material eksik. Index: {index}");
            return false;
        }

        if (def.supportsColorOverride && def.baseMaterial == null)
        {
            Debug.LogError($"[DominoSandboxBuilder] supportsColorOverride açık ama baseMaterial yok. Index: {index}");
            return false;
        }

        return true;
    }

    private PlaceableDefinition GetSelectedPlaceable()
    {
        if (placeables == null || placeables.Count == 0)
            return null;

        if (selectedPlaceableIndex < 0 || selectedPlaceableIndex >= placeables.Count)
            return null;

        return placeables[selectedPlaceableIndex];
    }

    public string GetSelectedPlaceableId()
    {
        PlaceableDefinition selected = GetSelectedPlaceable();
        return selected != null ? selected.id : string.Empty;
    }

    private void RebuildPreview()
    {
        DestroyPreview();

        PlaceableDefinition selected = GetSelectedPlaceable();
        if (selected == null)
            return;

        if (!ValidatePlaceable(selected, selectedPlaceableIndex))
            return;

        previewInstance = Instantiate(selected.prefab);
        previewInstance.name = selected.prefab.name + "_Preview";

        previewRenderers = previewInstance.GetComponentsInChildren<Renderer>(true);
        previewColliders = previewInstance.GetComponentsInChildren<Collider>(true);
        previewRigidbodies = previewInstance.GetComponentsInChildren<Rigidbody>(true);

        foreach (Collider col in previewColliders)
            col.enabled = false;

        foreach (Rigidbody rb in previewRigidbodies)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.detectCollisions = false;
        }

        previewRuntimeMaterial = new Material(selected.previewMaterial);

        if (selected.supportsColorOverride)
            SetPreviewMaterialColorSafe(previewRuntimeMaterial, currentPlaceableColor);

        ApplyMaterialToRenderers(previewRenderers, previewRuntimeMaterial);
        SetPreviewVisible(false);

        if (debugLogs)
            Debug.Log($"[DominoSandboxBuilder] Preview rebuild edildi. Selected: {selected.id}");
    }

    private void DestroyPreview()
    {
        if (previewInstance != null)
            Destroy(previewInstance);

        if (previewRuntimeMaterial != null)
            Destroy(previewRuntimeMaterial);

        previewInstance = null;
        previewRenderers = null;
        previewColliders = null;
        previewRigidbodies = null;
        previewRuntimeMaterial = null;
        canPlace = false;
    }

    private Quaternion GetPlacementRotation()
    {
        Quaternion yawRotation = Quaternion.Euler(0f, currentYaw, 0f);

        if (placeSidewaysOnX)
            yawRotation *= Quaternion.Euler(0f, 0f, sidewaysXAngle);

        yawRotation *= Quaternion.Euler(prefabRotationOffset);

        return yawRotation;
    }

    private Quaternion GetPlacementRotationFromYaw(float yaw)
    {
        Quaternion yawRotation = Quaternion.Euler(0f, yaw, 0f);

        if (placeSidewaysOnX)
            yawRotation *= Quaternion.Euler(0f, 0f, sidewaysXAngle);

        yawRotation *= Quaternion.Euler(prefabRotationOffset);

        return yawRotation;
    }

    private Quaternion GetPlacementRotationFromYawWithSettings(float yaw, bool sidewaysOnX)
    {
        Quaternion yawRotation = Quaternion.Euler(0f, yaw, 0f);

        if (sidewaysOnX)
            yawRotation *= Quaternion.Euler(0f, 0f, sidewaysXAngle);

        yawRotation *= Quaternion.Euler(prefabRotationOffset);

        return yawRotation;
    }

    public void ToggleSidewaysPlacement()
    {
        placeSidewaysOnX = !placeSidewaysOnX;

        if (isPathMode)
            UpdatePathPreview();
        else
            UpdatePreview();

        if (debugLogs)
            Debug.Log("[DominoSandboxBuilder] Sideways placement: " + placeSidewaysOnX);
    }

    public void SetSidewaysPlacement(bool enabled)
    {
        placeSidewaysOnX = enabled;

        if (isPathMode)
            UpdatePathPreview();
        else
            UpdatePreview();

        if (debugLogs)
            Debug.Log("[DominoSandboxBuilder] Sideways placement set to: " + placeSidewaysOnX);
    }

    private void HandlePathModeShortcut()
    {
        if (Keyboard.current == null)
            return;

        if (!Keyboard.current.cKey.wasPressedThisFrame)
            return;

        SetPathMode(!isPathMode);
    }

    public void TogglePathMode()
    {
        SetPathMode(!isPathMode);
    }

    public void SetPathMode(bool enabled)
    {
        isPathMode = enabled;

        if (isPathMode)
        {
            isEraseMode = false;
            isPushMode = false;
            canPlace = false;

            pathPoints.Clear();
            pathPreviewPositions.Clear();
            pathPreviewRotations.Clear();

            SetPreviewVisible(false);

            SetPushPointIndicatorVisible(false);
        }
        else
        {
            pathPoints.Clear();
            pathPreviewPositions.Clear();
            pathPreviewRotations.Clear();
        }

        ClearPathPreviewGhosts();
        RefreshPushModeVisuals();

        if (debugLogs)
            Debug.Log("[DominoSandboxBuilder] Path mode: " + isPathMode);
    }

    public void SetPushMode(bool enabled)
    {
        isPushMode = enabled;

        if (isPushMode)
        {
            isEraseMode = false;
            isPathMode = false;
            canPlace = false;
            SetPreviewVisible(false);
            pathPoints.Clear();
            pathPreviewPositions.Clear();
            pathPreviewRotations.Clear();
            ClearPathPreviewGhosts();
        }

        RefreshPushModeVisuals();

        if (debugLogs)
            Debug.Log("[DominoSandboxBuilder] Push mode: " + isPushMode);
    }

    public void TogglePushMode()
    {
        SetPushMode(!isPushMode);
    }

    private void HandlePushModeToggle()
    {
        if (!WasPressedThisFrame(toggleStartPanelAction))
            return;

        SetPushMode(!isPushMode);

        if (debugLogs)
            Debug.Log($"[DominoSandboxBuilder] Push mode: {isPushMode}");
    }

    private void RefreshPushModeVisuals()
    {
        if (pushModeText != null)
            pushModeText.SetActive(isPushMode);

        SetPushPointIndicatorVisible(false);

        RefreshPushModeHiddenUI();
    }

    private void RefreshPushModeHiddenUI()
    {
        bool shouldShow = !isPushMode;

        if (uiObjectsToHideInPushMode == null || uiObjectsToHideInPushMode.Count == 0)
            return;

        for (int i = 0; i < uiObjectsToHideInPushMode.Count; i++)
        {
            if (uiObjectsToHideInPushMode[i] != null)
                uiObjectsToHideInPushMode[i].SetActive(shouldShow);
        }
    }

    private void HandleMagnetModeToggle()
    {
        if (!magnetModeEnabled || Keyboard.current == null)
            return;

        if (!Keyboard.current.vKey.wasPressedThisFrame)
            return;

        isMagnetMode = !isMagnetMode;
        RefreshMagnetModeVisuals();

        if (debugLogs)
            Debug.Log($"[DominoSandboxBuilder] Magnet mode: {(isMagnetMode ? "ON" : "OFF")}");
    }

    private void RefreshMagnetModeVisuals()
    {
        if (magnetModeOnText != null)
            magnetModeOnText.SetActive(isMagnetMode);

        if (magnetModeOffText != null)
            magnetModeOffText.SetActive(!isMagnetMode);
    }

    private void HandleEraseModeToggle()
    {
        if (!WasPressedThisFrame(toggleEraseModeAction))
            return;

        isEraseMode = !isEraseMode;

        if (isEraseMode)
        {
            isPushMode = false;
            isPathMode = false;
            pathPoints.Clear();
            pathPreviewPositions.Clear();
            pathPreviewRotations.Clear();
            ClearPathPreviewGhosts();
        }

        SetPreviewVisible(false);
        RefreshPushModeVisuals();

        if (debugLogs)
            Debug.Log($"[DominoSandboxBuilder] Erase mode: {isEraseMode}");
    }

    private void HandlePathMode()
    {
        canPlace = false;

        SetPushPointIndicatorVisible(false);

        if (IsCommonInputBlocked())
        {
            pathPreviewPositions.Clear();
            pathPreviewRotations.Clear();
            ClearPathPreviewGhosts();
            SetPreviewVisible(false);
            return;
        }

        UpdatePathPreview();

        if (!IsPlaceRequestedThisFrame())
            return;

        if (!TryGetPlacementPointFromCursor(out Vector3 clickedPoint))
            return;

        if (pathPoints.Count > 0 && Vector3.Distance(pathPoints[pathPoints.Count - 1], clickedPoint) < 0.01f)
        {
            if (debugLogs)
                Debug.LogWarning("[DominoSandboxBuilder] Yeni path noktası önceki noktaya fazla yakın, atlandı.");
            return;
        }

        pathPoints.Add(clickedPoint);

        if (pathPoints.Count < 2)
        {
            if (debugLogs)
                Debug.Log("[DominoSandboxBuilder] Path first point selected: " + clickedPoint);
            return;
        }

        PathBuildSettings settings = CaptureCurrentPathBuildSettings();
        RebuildPathNeighborhoodAfterPointAdded(settings);

        pathPreviewPositions.Clear();
        pathPreviewRotations.Clear();
        ClearPathPreviewGhosts();

        if (debugLogs)
            Debug.Log($"[DominoSandboxBuilder] New path segment built. Segment Count={pathSegments.Count}");
    }

    private PathBuildSettings CaptureCurrentPathBuildSettings()
    {
        return new PathBuildSettings
        {
            definitionIndex = selectedPlaceableIndex,
            color = currentPlaceableColor,
            sidewaysOnX = placeSidewaysOnX,
            yaw = currentYaw
        };
    }

    private void RebuildPathNeighborhoodAfterPointAdded(PathBuildSettings settings)
    {
        int pointCount = pathPoints.Count;
        if (pointCount < 2)
            return;

        if (pathSegments.Count > 0 && pointCount >= 3)
        {
            int previousSegmentIndex = pointCount - 3;
            RebuildExistingPathSegment(previousSegmentIndex);
        }

        Vector3 start = pathPoints[pointCount - 2];
        Vector3 end = pathPoints[pointCount - 1];
        BuildOnlyLastPathSegment(start, end, settings);
    }

    private void RebuildExistingPathSegment(int segmentIndex)
    {
        if (segmentIndex < 0 || segmentIndex >= pathSegments.Count)
            return;

        PathSegmentData segment = pathSegments[segmentIndex];
        if (segment == null)
            return;

        RemoveSegmentSpawnedObjects(segment);
        BuildSegmentObjects(
            segment,
            GetPathPointOrNull(segmentIndex - 1),
            GetPathPointOrNull(segmentIndex + 2));

        for (int i = 0; i < segment.spawnedObjects.Count; i++)
        {
            GameObject spawned = segment.spawnedObjects[i];
            if (spawned != null && !currentPathObjects.Contains(spawned))
                currentPathObjects.Add(spawned);
        }
    }

    private void RemoveSegmentSpawnedObjects(PathSegmentData segment)
    {
        if (segment == null)
            return;

        for (int i = segment.spawnedObjects.Count - 1; i >= 0; i--)
        {
            GameObject obj = segment.spawnedObjects[i];
            if (obj == null)
                continue;

            currentPathObjects.Remove(obj);
            RemovePlacedObjectRecord(obj);
            Destroy(obj);
        }

        segment.spawnedObjects.Clear();
    }

    private Vector3? GetPathPointOrNull(int index)
    {
        if (index < 0 || index >= pathPoints.Count)
            return null;

        return pathPoints[index];
    }

    private void RemovePlacedObjectRecord(GameObject root)
    {
        if (root == null)
            return;

        for (int i = placedObjects.Count - 1; i >= 0; i--)
        {
            if (placedObjects[i] != null && placedObjects[i].root == root)
            {
                placedObjects.RemoveAt(i);
                break;
            }
        }
    }

    private void BuildOnlyLastPathSegment(Vector3 start, Vector3 end, PathBuildSettings settings)
    {
        int endIndex = pathPoints.Count - 1;
        int startIndex = endIndex - 1;

        PathSegmentData segment = new PathSegmentData
        {
            start = start,
            end = end,
            definitionIndex = settings.definitionIndex,
            color = settings.color,
            sidewaysOnX = settings.sidewaysOnX,
            yawAtBuildTime = settings.yaw
        };

        BuildSegmentObjects(segment, GetPathPointOrNull(startIndex - 1), GetPathPointOrNull(endIndex + 1));

        if (segment.spawnedObjects.Count > 0)
        {
            pathSegments.Add(segment);

            for (int i = 0; i < segment.spawnedObjects.Count; i++)
                currentPathObjects.Add(segment.spawnedObjects[i]);

            chainPhysicsActivated = false;
            MarkSnapshotDirty();

            if (saveSnapshotOnEveryBuildChange)
                SaveSnapshotNow();
        }
    }

    private bool TryGetPlacementPointFromCursor(out Vector3 result)
    {
        result = Vector3.zero;

        if (buildCamera == null || pointAction == null || pointAction.action == null)
            return false;

        Vector2 screenPos = pointAction.action.ReadValue<Vector2>();
        Ray ray = buildCamera.ScreenPointToRay(screenPos);

        if (drawRay)
            Debug.DrawRay(ray.origin, ray.direction * maxRayDistance, Color.cyan);

        if (!Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, placementMask, QueryTriggerInteraction.Ignore))
            return false;

        PlaceableDefinition selected = GetSelectedPlaceable();
        if (selected == null || selected.prefab == null)
            return false;

        Quaternion placementRotation = GetPlacementRotation();
        if (!TryGetPlacementVerticalExtent(selected.prefab, placementRotation, out float halfHeight))
            return false;

        result = hit.point + hit.normal * (halfHeight + surfaceOffset + pathSurfaceYOffset);
        return true;
    }

    private void BuildSegmentObjects(PathSegmentData segment, Vector3? prevPoint, Vector3? nextPoint)
    {
        if (segment == null)
            return;

        if (segment.definitionIndex < 0 || segment.definitionIndex >= placeables.Count)
            return;

        PlaceableDefinition selected = placeables[segment.definitionIndex];
        if (selected == null || selected.prefab == null)
            return;

        if (!selected.includeInDominoChain)
        {
            Debug.LogWarning("[DominoSandboxBuilder] Seçili obje domino zincirine dahil değil. Path mode için includeInDominoChain açık olmalı.");
            return;
        }

        if (!TryGetDominoMetrics(selected.prefab, out _, out float dominoWidth, out float dominoDepth))
        {
            Debug.LogError("[DominoSandboxBuilder] Domino ölçüsü okunamadı. Prefab üzerinde Renderer veya Collider yok.");
            return;
        }

        float spacing = manualPathSpacing > 0.0001f
            ? manualPathSpacing
            : Mathf.Max(dominoDepth * spacingMultiplier, 0.01f);

        List<Vector3> sampledPoints = SamplePathSegmentPoints(segment.start, segment.end, prevPoint, nextPoint);

        if (sampledPoints == null || sampledPoints.Count < 2)
            return;

        float totalLength = 0f;
        for (int i = 1; i < sampledPoints.Count; i++)
            totalLength += Vector3.Distance(sampledPoints[i - 1], sampledPoints[i]);

        if (totalLength < 0.001f)
            return;

        bool includeStartPoint = !prevPoint.HasValue;
        bool includeEndPoint = !nextPoint.HasValue;
        List<float> distancesToPlace = BuildPlacementDistances(sampledPoints, totalLength, spacing, includeStartPoint, includeEndPoint);

        for (int i = 0; i < distancesToPlace.Count; i++)
        {
            GetPointAndTangentAtDistance(sampledPoints, distancesToPlace[i], out Vector3 pos, out Vector3 tangent);

            Vector3 flatTangent = new Vector3(tangent.x, 0f, tangent.z);
            if (flatTangent.sqrMagnitude < 0.0001f)
                flatTangent = Vector3.forward;

            float yaw = Mathf.Atan2(flatTangent.x, flatTangent.z) * Mathf.Rad2Deg;
            Quaternion rotation = GetPlacementRotationFromYawWithSettings(yaw, segment.sidewaysOnX);

            GameObject spawned = SpawnPathDominoWithSettings(segment.definitionIndex, pos, rotation, segment.color);
            if (spawned != null)
                segment.spawnedObjects.Add(spawned);
        }

        if (debugLogs)
        {
            Debug.Log($"[DominoSandboxBuilder] Segment built. Count={segment.spawnedObjects.Count}, Length={totalLength:F3}, Spacing={spacing:F3}, Width={dominoWidth:F3}, Depth={dominoDepth:F3}");
        }
    }

    private void UpdatePathPreview()
    {
        pathPreviewPositions.Clear();
        pathPreviewRotations.Clear();

        if (!showPathPreview)
        {
            ClearPathPreviewGhosts();
            SetPreviewVisible(false);
            return;
        }

        if (previewInstance == null)
        {
            ClearPathPreviewGhosts();
            SetPreviewVisible(false);
            return;
        }

        if (!TryGetPlacementPointFromCursor(out Vector3 hoverPoint))
        {
            ClearPathPreviewGhosts();
            SetPreviewVisible(false);
            return;
        }

        if (pathPoints.Count == 0)
        {
            ClearPathPreviewGhosts();

            PlaceableDefinition selected = GetSelectedPlaceable();
            if (selected != null && selected.supportsColorOverride && previewRuntimeMaterial != null)
                SetPreviewMaterialColorSafe(previewRuntimeMaterial, currentPlaceableColor);

            previewRotation = GetPlacementRotation();
            previewPosition = hoverPoint;
            previewInstance.transform.SetPositionAndRotation(previewPosition, previewRotation);
            SetPreviewVisible(true);
            return;
        }

        BuildPathPreviewBetween(pathPoints[pathPoints.Count - 1], hoverPoint);
        RebuildPathPreviewGhosts();
        SetPreviewVisible(false);
    }

    private void BuildPathPreviewBetween(Vector3 start, Vector3 end)
    {
        PlaceableDefinition selected = GetSelectedPlaceable();
        if (selected == null || selected.prefab == null)
            return;

        if (!TryGetDominoMetrics(selected.prefab, out _, out _, out float dominoDepth))
            return;

        float spacing = manualPathSpacing > 0.0001f
            ? manualPathSpacing
            : Mathf.Max(dominoDepth * spacingMultiplier, 0.01f);

        Vector3? prevPoint = pathPoints.Count >= 2
            ? pathPoints[pathPoints.Count - 2]
            : (Vector3?)null;

        List<Vector3> sampledPoints = SamplePathSegmentPoints(start, end, prevPoint, null);

        if (sampledPoints == null || sampledPoints.Count < 2)
            return;

        float totalLength = 0f;
        for (int i = 1; i < sampledPoints.Count; i++)
            totalLength += Vector3.Distance(sampledPoints[i - 1], sampledPoints[i]);

        if (totalLength < 0.001f)
            return;

        bool includeStartPoint = pathPoints.Count < 2;
        bool includeEndPoint = true;
        List<float> distancesToPlace = BuildPlacementDistances(sampledPoints, totalLength, spacing, includeStartPoint, includeEndPoint);

        for (int i = 0; i < distancesToPlace.Count; i++)
        {
            GetPointAndTangentAtDistance(sampledPoints, distancesToPlace[i], out Vector3 pos, out Vector3 tangent);

            Vector3 flatTangent = new Vector3(tangent.x, 0f, tangent.z);
            if (flatTangent.sqrMagnitude < 0.0001f)
                flatTangent = Vector3.forward;

            float yaw = Mathf.Atan2(flatTangent.x, flatTangent.z) * Mathf.Rad2Deg;
            Quaternion rotation = GetPlacementRotationFromYawWithSettings(yaw, placeSidewaysOnX);

            pathPreviewPositions.Add(pos);
            pathPreviewRotations.Add(rotation);
        }
    }


    private List<float> BuildPlacementDistances(List<Vector3> polyline, float totalLength, float spacing, bool includeStartPoint, bool includeEndPoint)
    {
        List<float> distancesToPlace = useAdaptiveCornerDensity
            ? BuildAdaptivePlacementDistances(polyline, totalLength, spacing, includeStartPoint, includeEndPoint)
            : BuildUniformPlacementDistances(totalLength, spacing, includeStartPoint, includeEndPoint);

        EnsureMinimumPlacementCount(distancesToPlace, totalLength, spacing, includeStartPoint, includeEndPoint);
        return distancesToPlace;
    }

    private float GetInteriorJointTrimDistance(float totalLength, float spacing)
    {
        float trimBySpacing = Mathf.Max(0f, spacing * interiorJointTrimScale);
        float trimByLength = Mathf.Max(0f, totalLength * 0.08f);
        return Mathf.Min(trimBySpacing, trimByLength);
    }

    private List<float> BuildAdaptivePlacementDistances(List<Vector3> polyline, float totalLength, float spacing, bool includeStartPoint, bool includeEndPoint)
    {
        if (polyline == null || polyline.Count < 2)
            return BuildUniformPlacementDistances(totalLength, spacing, includeStartPoint, includeEndPoint);

        List<float> distances = new List<float>();

        float interiorTrim = GetInteriorJointTrimDistance(totalLength, spacing);
        float startDistance = includeStartPoint ? 0f : Mathf.Min(interiorTrim, Mathf.Max(0f, totalLength * 0.15f));
        float endLimit = includeEndPoint ? totalLength : Mathf.Max(totalLength - Mathf.Min(interiorTrim, Mathf.Max(0f, totalLength * 0.15f)), startDistance);

        if (includePathEndpoints && includeStartPoint)
            distances.Add(0f);

        if (endLimit <= startDistance + 0.0001f)
        {
            if (includeEndPoint && (!includePathEndpoints || distances.Count == 0 || Mathf.Abs(distances[distances.Count - 1] - totalLength) > 0.01f))
                distances.Add(totalLength);
            return distances;
        }

        float currentDistance = startDistance;
        if (!includePathEndpoints && !includeStartPoint)
            currentDistance = startDistance;

        if (!includePathEndpoints && includeStartPoint)
            currentDistance = 0f;

        if (!includePathEndpoints || !includeStartPoint)
            distances.Add(currentDistance);

        float safeMinStep = Mathf.Max(0.01f, spacing * minimumCurveSpacingScale);
        float safeMaxAngle = Mathf.Max(1f, maxDegreesPerDominoOnCurves);

        int guard = 0;
        while (currentDistance < endLimit - 0.0001f && guard++ < 10000)
        {
            float testDistance = Mathf.Min(currentDistance + spacing, endLimit);

            GetPointAndTangentAtDistance(polyline, currentDistance, out _, out Vector3 startTangent);
            GetPointAndTangentAtDistance(polyline, testDistance, out _, out Vector3 endTangent);

            Vector3 a = new Vector3(startTangent.x, 0f, startTangent.z).normalized;
            Vector3 b = new Vector3(endTangent.x, 0f, endTangent.z).normalized;

            if (a.sqrMagnitude < 0.0001f) a = Vector3.forward;
            if (b.sqrMagnitude < 0.0001f) b = a;

            float angle = Vector3.Angle(a, b);
            float spacingScale = angle > safeMaxAngle
                ? Mathf.Clamp01(safeMaxAngle / angle)
                : 1f;

            spacingScale = Mathf.Clamp(spacingScale, minimumCurveSpacingScale, 1f);

            float step = Mathf.Max(safeMinStep, spacing * spacingScale);
            float nextDistance = Mathf.Min(currentDistance + step, endLimit);

            if (endLimit - nextDistance < safeMinStep * 0.45f)
                nextDistance = endLimit;

            if (nextDistance <= currentDistance + 0.0001f)
                break;

            currentDistance = nextDistance;

            if (!includeEndPoint && currentDistance >= totalLength - 0.0001f)
                break;

            if (distances.Count == 0 || Mathf.Abs(distances[distances.Count - 1] - currentDistance) > 0.002f)
                distances.Add(currentDistance);
        }

        if (includePathEndpoints && includeEndPoint)
        {
            if (distances.Count == 0 || Mathf.Abs(distances[distances.Count - 1] - totalLength) > 0.01f)
                distances.Add(totalLength);
        }
        else if (!includeEndPoint && distances.Count > 0 && distances[distances.Count - 1] >= totalLength - 0.0001f)
        {
            distances.RemoveAt(distances.Count - 1);
        }

        return distances;
    }

    private List<float> BuildUniformPlacementDistances(float totalLength, float spacing, bool includeStartPoint, bool includeEndPoint)
    {
        List<float> distancesToPlace = new List<float>();

        float interiorTrim = GetInteriorJointTrimDistance(totalLength, spacing);

        if (includePathEndpoints)
        {
            float startDistance = includeStartPoint ? 0f : interiorTrim;
            float endDistance = includeEndPoint ? totalLength : Mathf.Max(totalLength - interiorTrim, startDistance);

            if (includeStartPoint)
                distancesToPlace.Add(0f);
            else if (startDistance > 0.0001f)
                distancesToPlace.Add(startDistance);

            for (float d = spacing; d < totalLength; d += spacing)
            {
                if (!includeStartPoint && d < startDistance)
                    continue;

                if (!includeEndPoint && d > endDistance)
                    break;

                distancesToPlace.Add(d);
            }

            if (includeEndPoint)
            {
                if (distancesToPlace.Count == 0 || Mathf.Abs(distancesToPlace[distancesToPlace.Count - 1] - totalLength) > 0.01f)
                    distancesToPlace.Add(totalLength);
            }
            else if (endDistance > 0.0001f)
            {
                if (distancesToPlace.Count == 0 || Mathf.Abs(distancesToPlace[distancesToPlace.Count - 1] - endDistance) > 0.01f)
                    distancesToPlace.Add(endDistance);
            }
        }
        else
        {
            float startDistance = includeStartPoint ? 0f : interiorTrim;
            float endDistance = includeEndPoint ? totalLength : Mathf.Max(totalLength - interiorTrim, startDistance);

            for (float d = startDistance; d <= endDistance + 0.0001f; d += spacing)
            {
                if (!includeStartPoint && d <= 0.0001f)
                    continue;

                if (!includeEndPoint && d >= totalLength - 0.0001f)
                    continue;

                distancesToPlace.Add(d);
            }
        }

        return distancesToPlace;
    }

    private void EnsureMinimumPlacementCount(List<float> distancesToPlace, float totalLength, float spacing, bool includeStartPoint, bool includeEndPoint)
    {
        if (distancesToPlace.Count >= minimumPathDominoCount)
            return;

        distancesToPlace.Clear();

        float fallbackStart = includeStartPoint ? 0f : Mathf.Min(spacing, totalLength * 0.25f);
        float fallbackEnd = includeEndPoint ? totalLength : Mathf.Max(totalLength - spacing, fallbackStart);

        int forcedCount = Mathf.Max(minimumPathDominoCount, (includeStartPoint || includeEndPoint || includePathEndpoints) ? 2 : 1);

        if (Mathf.Abs(fallbackEnd - fallbackStart) < 0.0001f)
        {
            distancesToPlace.Add(fallbackStart);
            return;
        }

        if (forcedCount == 1)
        {
            distancesToPlace.Add((fallbackStart + fallbackEnd) * 0.5f);
        }
        else
        {
            for (int i = 0; i < forcedCount; i++)
            {
                float t = i / (float)(forcedCount - 1);
                distancesToPlace.Add(Mathf.Lerp(fallbackStart, fallbackEnd, t));
            }
        }
    }

    private List<Vector3> SamplePathSegmentPoints(Vector3 start, Vector3 end, Vector3? prevPoint, Vector3? nextPoint)
    {
        List<Vector3> result = new List<Vector3>();

        if (!useSmoothSplinePath)
        {
            result.Add(start);
            result.Add(end);
            return result;
        }

        Vector3 direct = end - start;
        if (direct.sqrMagnitude < 0.000001f)
        {
            result.Add(start);
            result.Add(end);
            return result;
        }

        float segmentLength = direct.magnitude;
        float tangentClampLength = Mathf.Max(0.001f, segmentLength * maxTangentLengthScale);

        Vector3 startTangent = prevPoint.HasValue
            ? ((end - prevPoint.Value) * 0.5f * cornerTangentStrength)
            : direct;

        Vector3 endTangent = nextPoint.HasValue
            ? ((nextPoint.Value - start) * 0.5f * cornerTangentStrength)
            : direct;

        startTangent = Vector3.ClampMagnitude(startTangent, tangentClampLength);
        endTangent = Vector3.ClampMagnitude(endTangent, tangentClampLength);

        int steps = Mathf.Max(2, splineSubdivisionsPerSegment);
        for (int step = 0; step < steps; step++)
        {
            float t = step / (float)steps;
            Vector3 point = CubicHermite(start, end, startTangent, endTangent, t);

            if (result.Count == 0 || Vector3.Distance(result[result.Count - 1], point) > 0.0005f)
                result.Add(point);
        }

        if (result.Count == 0 || Vector3.Distance(result[result.Count - 1], end) > 0.0005f)
            result.Add(end);

        return result;
    }

    private static Vector3 CubicHermite(Vector3 start, Vector3 end, Vector3 startTangent, Vector3 endTangent, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        float h00 = 2f * t3 - 3f * t2 + 1f;
        float h10 = t3 - 2f * t2 + t;
        float h01 = -2f * t3 + 3f * t2;
        float h11 = t3 - t2;

        return (h00 * start) + (h10 * startTangent) + (h01 * end) + (h11 * endTangent);
    }

    private void RebuildPathPreviewGhosts()
    {
        ClearPathPreviewGhosts();

        PlaceableDefinition selected = GetSelectedPlaceable();
        if (selected == null || selected.prefab == null)
            return;

        if (pathPreviewPositions.Count == 0 || pathPreviewRotations.Count != pathPreviewPositions.Count)
            return;

        for (int i = 0; i < pathPreviewPositions.Count; i++)
        {
            GameObject ghost = Instantiate(selected.prefab, pathPreviewPositions[i], pathPreviewRotations[i]);
            ghost.name = selected.prefab.name + "_PathPreviewGhost_" + i;

            Renderer[] rends = ghost.GetComponentsInChildren<Renderer>(true);
            Collider[] cols = ghost.GetComponentsInChildren<Collider>(true);
            Rigidbody[] rbs = ghost.GetComponentsInChildren<Rigidbody>(true);

            for (int c = 0; c < cols.Length; c++)
                cols[c].enabled = false;

            for (int r = 0; r < rbs.Length; r++)
            {
                rbs[r].isKinematic = true;
                rbs[r].useGravity = false;
                rbs[r].detectCollisions = false;
            }

            Material ghostMat = new Material(selected.previewMaterial);

            if (selected.supportsColorOverride)
            {
                Color previewColor = currentPlaceableColor;
                previewColor.a = pathPreviewColor.a;
                SetPreviewMaterialColorSafe(ghostMat, previewColor);
            }

            ApplyMaterialToRenderers(rends, ghostMat);
            pathPreviewGhosts.Add(ghost);
        }
    }

    private void ClearPathPreviewGhosts()
    {
        for (int i = pathPreviewGhosts.Count - 1; i >= 0; i--)
        {
            if (pathPreviewGhosts[i] != null)
                Destroy(pathPreviewGhosts[i]);
        }

        pathPreviewGhosts.Clear();
    }

    private List<Vector3> SampleCatmullRomPolyline(List<Vector3> controlPoints, int subdivisionsPerSegment)
    {
        List<Vector3> result = new List<Vector3>();

        if (controlPoints == null || controlPoints.Count == 0)
            return result;

        if (controlPoints.Count == 1)
        {
            result.Add(controlPoints[0]);
            return result;
        }

        subdivisionsPerSegment = Mathf.Max(2, subdivisionsPerSegment);

        for (int i = 0; i < controlPoints.Count - 1; i++)
        {
            Vector3 p0 = i == 0 ? controlPoints[i] : controlPoints[i - 1];
            Vector3 p1 = controlPoints[i];
            Vector3 p2 = controlPoints[i + 1];
            Vector3 p3 = i + 2 < controlPoints.Count ? controlPoints[i + 2] : controlPoints[i + 1];

            int steps = subdivisionsPerSegment;
            for (int step = 0; step < steps; step++)
            {
                float t = step / (float)steps;
                Vector3 point = CatmullRom(p0, p1, p2, p3, t);

                if (result.Count == 0 || Vector3.Distance(result[result.Count - 1], point) > 0.0005f)
                    result.Add(point);
            }
        }

        Vector3 last = controlPoints[controlPoints.Count - 1];
        if (result.Count == 0 || Vector3.Distance(result[result.Count - 1], last) > 0.0005f)
            result.Add(last);

        return result;
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        return 0.5f * (
            (2f * p1) +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3
        );
    }

    private void GetPointAndTangentAtDistance(List<Vector3> polyline, float targetDistance, out Vector3 position, out Vector3 tangent)
    {
        position = polyline != null && polyline.Count > 0 ? polyline[0] : Vector3.zero;
        tangent = polyline != null && polyline.Count > 1 ? (polyline[1] - polyline[0]).normalized : Vector3.forward;

        if (polyline == null || polyline.Count == 0)
            return;

        if (targetDistance <= 0f)
        {
            if (polyline.Count > 1)
                tangent = (polyline[1] - polyline[0]).normalized;
            return;
        }

        float accumulated = 0f;
        for (int i = 1; i < polyline.Count; i++)
        {
            Vector3 a = polyline[i - 1];
            Vector3 b = polyline[i];
            float segLength = Vector3.Distance(a, b);

            if (segLength < 0.0001f)
                continue;

            if (accumulated + segLength >= targetDistance)
            {
                float localT = Mathf.InverseLerp(accumulated, accumulated + segLength, targetDistance);
                position = Vector3.Lerp(a, b, localT);
                tangent = (b - a).normalized;
                return;
            }

            accumulated += segLength;
        }

        position = polyline[polyline.Count - 1];
        tangent = polyline.Count > 1
            ? (polyline[polyline.Count - 1] - polyline[polyline.Count - 2]).normalized
            : Vector3.forward;
    }

    private void ClearPathSegments()
    {
        for (int i = pathSegments.Count - 1; i >= 0; i--)
        {
            PathSegmentData seg = pathSegments[i];
            if (seg == null)
                continue;

            for (int j = seg.spawnedObjects.Count - 1; j >= 0; j--)
            {
                GameObject go = seg.spawnedObjects[j];
                if (go == null)
                    continue;

                for (int p = placedObjects.Count - 1; p >= 0; p--)
                {
                    if (placedObjects[p] != null && placedObjects[p].root == go)
                    {
                        placedObjects.RemoveAt(p);
                        break;
                    }
                }

                Destroy(go);
            }

            seg.spawnedObjects.Clear();
        }

        pathSegments.Clear();
        currentPathObjects.Clear();
    }

    private GameObject SpawnPathDominoWithSettings(int definitionIndex, Vector3 position, Quaternion rotation, Color forcedColor)
    {
        if (definitionIndex < 0 || definitionIndex >= placeables.Count)
            return null;

        PlaceableDefinition def = placeables[definitionIndex];
        if (def == null || def.prefab == null)
            return null;

        GameObject spawned = Instantiate(def.prefab, position, rotation);
        spawned.name = string.IsNullOrWhiteSpace(def.id)
            ? $"{def.prefab.name}_{placedObjects.Count}"
            : $"{def.id}_{placedObjects.Count}";

        Rigidbody[] rbs = spawned.GetComponentsInChildren<Rigidbody>(true);
        foreach (Rigidbody rb in rbs)
            ConfigurePlacedStaticBody(rb);

        Renderer[] spawnedRenderers = spawned.GetComponentsInChildren<Renderer>(true);

        if (def.supportsColorOverride && def.baseMaterial != null)
        {
            ApplySharedMaterialAndColorOverride(spawnedRenderers, def.baseMaterial, forcedColor);
        }
        else if (optimizePlacedRenderers)
        {
            for (int i = 0; i < spawnedRenderers.Length; i++)
                OptimizeRendererForDomino(spawnedRenderers[i]);
        }

        placedObjects.Add(new PlacedObjectData
        {
            root = spawned,
            definitionIndex = definitionIndex,
            placedColor = forcedColor
        });

        return spawned;
    }

    private void HandlePushMode()
    {
        canPlace = false;
        SetPreviewVisible(false);

        if (buildCamera == null || pointAction == null || pointAction.action == null)
        {
            SetPushPointIndicatorVisible(false);
            return;
        }

        if (IsCommonInputBlocked())
        {
            SetPushPointIndicatorVisible(false);
            return;
        }

        Vector2 screenPos = pointAction.action.ReadValue<Vector2>();
        Ray ray = buildCamera.ScreenPointToRay(screenPos);

        if (drawRay)
            Debug.DrawRay(ray.origin, ray.direction * maxRayDistance, Color.yellow);

        if (!Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, pushMask, QueryTriggerInteraction.Ignore))
        {
            SetPushPointIndicatorVisible(false);
            return;
        }

        GameObject placedRoot = FindPlacedRoot(hit.collider.transform);
        if (placedRoot == null)
        {
            SetPushPointIndicatorVisible(false);
            return;
        }

        Rigidbody targetRb = placedRoot.GetComponent<Rigidbody>();
        if (targetRb == null)
            targetRb = placedRoot.GetComponentInChildren<Rigidbody>();

        if (targetRb == null)
        {
            SetPushPointIndicatorVisible(false);
            return;
        }

        UpdatePushIndicator(hit);

        if (WasPressedThisFrame(placeAction))
            PushPlacedObject(placedRoot, targetRb, hit);
    }

    private void UpdatePushIndicator(RaycastHit hit)
    {
        EnsurePushPointIndicatorInstance();
        if (pushPointIndicatorInstance == null)
            return;

        Vector3 indicatorPosition = hit.point + hit.normal * pushPointOffset;
        Vector3 lookDir = hit.normal.sqrMagnitude > 0.0001f ? hit.normal : Vector3.up;

        UpdatePushPointIndicatorTransform(indicatorPosition, Quaternion.LookRotation(lookDir, Vector3.up));
        SetPushPointIndicatorVisible(true);
    }

    private void PushPlacedObject(GameObject placedRoot, Rigidbody targetRb, RaycastHit hit)
    {
        if (placedRoot == null || targetRb == null)
            return;

        ActivateDominoPhysicsIfNeeded();
        ConfigureDynamicBody(targetRb);

        Vector3 surfaceBasedDir = Vector3.ProjectOnPlane(-hit.normal, Vector3.up);
        Vector3 camForward = Vector3.ProjectOnPlane(buildCamera.transform.forward, Vector3.up);

        if (surfaceBasedDir.sqrMagnitude < 0.0001f)
            surfaceBasedDir = camForward;

        if (camForward.sqrMagnitude < 0.0001f)
            camForward = surfaceBasedDir;

        surfaceBasedDir.Normalize();
        camForward.Normalize();

        Vector3 finalDir = Vector3.Lerp(surfaceBasedDir, camForward, Mathf.Clamp01(cameraDirectionWeight));
        if (finalDir.sqrMagnitude < 0.0001f)
            finalDir = camForward.sqrMagnitude > 0.0001f ? camForward : placedRoot.transform.forward;

        finalDir.Normalize();

        Vector3 forcePoint = hit.point + (-hit.normal * pushPointOffset);

        targetRb.AddForceAtPosition(finalDir * pushForce, forcePoint, pushForceMode);

        if (debugLogs)
        {
            Debug.Log($"[DominoSandboxBuilder] Push uygulandı -> Obj:{placedRoot.name} Dir:{finalDir} Force:{pushForce} Point:{forcePoint}");
        }
    }

    private void ActivateDominoPhysicsIfNeeded()
    {
        if (chainPhysicsActivated)
            return;

        for (int i = 0; i < placedObjects.Count; i++)
        {
            PlacedObjectData data = placedObjects[i];
            if (data == null || data.root == null)
                continue;

            if (data.definitionIndex < 0 || data.definitionIndex >= placeables.Count)
                continue;

            PlaceableDefinition def = placeables[data.definitionIndex];
            if (def == null || !def.includeInDominoChain)
                continue;

            Rigidbody[] rbs = data.root.GetComponentsInChildren<Rigidbody>(true);
            foreach (Rigidbody rb in rbs)
                ConfigureDynamicBody(rb);
        }

        chainPhysicsActivated = true;

        if (debugLogs)
            Debug.Log("[DominoSandboxBuilder] Domino chain physics aktif edildi.");
    }

    private void HandleEraseMode()
    {
        canPlace = false;
        SetPreviewVisible(false);

        SetPushPointIndicatorVisible(false);

        if (IsCommonInputBlocked())
            return;

        bool erasePressedThisFrame = WasPressedThisFrame(placeAction);
        bool eraseHeld = IsPressed(placeAction);

        if (erasePressedThisFrame || (allowEraseWhileHoldingClick && eraseHeld))
            TryEraseObjectUnderCursor();
    }

    private void HandleRotation()
    {
        if (IsBuildInputBlocked())
        {
            ResetHeldRotationState();
            return;
        }

        HandleDirectionalRotation(
            rotateLeftAction,
            -1f,
            ref rotateLeftHoldStartTime,
            ref rotateLeftHoldBoostConsumed);

        HandleDirectionalRotation(
            rotateRightAction,
            1f,
            ref rotateRightHoldStartTime,
            ref rotateRightHoldBoostConsumed);
    }

    private void HandleDirectionalRotation(InputActionReference actionRef, float directionSign, ref float holdStartTime, ref bool holdBoostConsumed)
    {
        if (actionRef == null || actionRef.action == null)
        {
            holdStartTime = -1f;
            holdBoostConsumed = false;
            return;
        }

        if (actionRef.action.WasPressedThisFrame())
        {
            currentYaw += directionSign * rotationStep;
            holdStartTime = Time.unscaledTime;
            holdBoostConsumed = false;
            return;
        }

        if (!actionRef.action.IsPressed())
        {
            holdStartTime = -1f;
            holdBoostConsumed = false;
            return;
        }

        if (holdBoostConsumed || holdStartTime < 0f)
            return;

        if (Time.unscaledTime - holdStartTime < heldRotateDelay)
            return;

        float extraStep = Mathf.Max(0f, heldRotateTotalStep - rotationStep);
        if (extraStep > 0f)
            currentYaw += directionSign * extraStep;

        holdBoostConsumed = true;
    }

    private void ResetHeldRotationState()
    {
        rotateLeftHoldStartTime = -1f;
        rotateRightHoldStartTime = -1f;
        rotateLeftHoldBoostConsumed = false;
        rotateRightHoldBoostConsumed = false;
    }

    private void UpdatePreview()
    {
        if (buildCamera == null || previewInstance == null)
        {
            canPlace = false;
            SetPreviewVisible(false);
            return;
        }

        if (pointAction == null || pointAction.action == null)
        {
            canPlace = false;
            SetPreviewVisible(false);
            return;
        }

        if (IsBuildInputBlocked())
        {
            canPlace = false;
            SetPreviewVisible(false);
            return;
        }

        PlaceableDefinition selected = GetSelectedPlaceable();
        if (selected != null && selected.supportsColorOverride)
            UpdatePreviewMaterialColor();

        if (TryGetPlacementPoseFromCursor(GetPlacementRotation(), out Vector3 solvedPosition, out Quaternion solvedRotation, out Vector3 solvedPivotWorld))
        {
            canPlace = true;
            previewPosition = solvedPosition;
            previewRotation = solvedRotation;
            previewPivotWorld = solvedPivotWorld;
            previewInstance.transform.SetPositionAndRotation(previewPosition, previewRotation);
            SetPreviewVisible(true);
        }
        else
        {
            canPlace = false;
            previewPivotWorld = Vector3.zero;
            SetPreviewVisible(false);
            SetPlacementPivotIndicatorVisible(false);
        }
    }

    private void HandlePlacementPivotAdjustment()
    {
        if (!allowCornerPivotEditing)
        {
            pivotAdjustHeldLastFrame = false;
            pivotAdjustFreezeActive = false;
            return;
        }

        bool ctrlHeld = Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed;

        if (!ctrlHeld || IsBuildInputBlocked())
        {
            pivotAdjustHeldLastFrame = false;
            pivotAdjustFreezeActive = false;
            return;
        }

        if (!TryGetRawPlacementHitPoint(out Vector3 currentHitPoint, out _))
        {
            pivotAdjustHeldLastFrame = false;
            pivotAdjustFreezeActive = false;
            return;
        }

        if (!pivotAdjustHeldLastFrame)
        {
            pivotAdjustHeldLastFrame = true;
            pivotAdjustReferenceHitPoint = currentHitPoint;
            pivotAdjustFreezeActive = canPlace;
            if (canPlace)
                pivotAdjustFrozenObjectPosition = previewPosition;
            return;
        }

        Vector3 flatDelta = Vector3.ProjectOnPlane(currentHitPoint - pivotAdjustReferenceHitPoint, Vector3.up);

        Quaternion rotation = GetPlacementRotation();
        if (TryGetNearestSupportPivotFromDelta(flatDelta, rotation, out Vector3 chosenPivot))
        {
            Vector3 previousPivot = currentLocalPlacementPivot;
            bool previousWasCustom = hasCustomPlacementPivot;

            currentLocalPlacementPivot = chosenPivot;
            hasCustomPlacementPivot = !IsBottomCenterPivot(chosenPivot, rotation);

            if (debugLogs && (!previousWasCustom || (previousPivot - currentLocalPlacementPivot).sqrMagnitude > 0.000001f || previousWasCustom != hasCustomPlacementPivot))
                Debug.Log($"[DominoSandboxBuilder] Placement pivot updated -> local {currentLocalPlacementPivot} | mode {(hasCustomPlacementPivot ? "custom" : "bottom-center")}");
        }
    }

    public void ResetPlacementPivotToDefault()
    {
        hasCustomPlacementPivot = false;
        currentLocalPlacementPivot = Vector3.zero;
        pivotAdjustHeldLastFrame = false;

        if (debugLogs)
            Debug.Log("[DominoSandboxBuilder] Placement pivot reset to default bottom center.");
    }

    private bool TryGetRawPlacementHit(out RaycastHit hit)
    {
        hit = default;

        if (buildCamera == null || pointAction == null || pointAction.action == null)
            return false;

        Vector2 screenPos = pointAction.action.ReadValue<Vector2>();
        Ray ray = buildCamera.ScreenPointToRay(screenPos);

        if (drawRay)
            Debug.DrawRay(ray.origin, ray.direction * maxRayDistance, Color.green);

        return Physics.Raycast(ray, out hit, maxRayDistance, placementMask, QueryTriggerInteraction.Ignore);
    }

    private bool TryGetRawPlacementHitPoint(out Vector3 hitPoint, out Vector3 hitNormal)
    {
        hitPoint = Vector3.zero;
        hitNormal = Vector3.up;

        if (!TryGetRawPlacementHit(out RaycastHit hit))
            return false;

        hitPoint = hit.point;
        hitNormal = hit.normal.sqrMagnitude > 0.0001f ? hit.normal.normalized : Vector3.up;
        return true;
    }

    private bool TryGetPlacementPoseFromCursor(Quaternion rotation, out Vector3 solvedPosition, out Quaternion solvedRotation, out Vector3 solvedPivotWorld)
    {
        solvedPosition = Vector3.zero;
        solvedRotation = rotation;
        solvedPivotWorld = Vector3.zero;

        if (!TryGetRawPlacementHit(out RaycastHit hit))
            return false;

        Vector3 hitPoint = hit.point;
        Vector3 hitNormal = hit.normal.sqrMagnitude > 0.0001f ? hit.normal.normalized : Vector3.up;

        PlaceableDefinition selected = GetSelectedPlaceable();
        if (selected == null || selected.prefab == null)
            return false;

        if (!TryResolvePlacementPivotLocal(selected.prefab, rotation, out Vector3 localPivot))
            return false;

        bool pivotFreezeActive = Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed && pivotAdjustFreezeActive;
        if (pivotFreezeActive)
        {
            solvedPosition = pivotAdjustFrozenObjectPosition;
            solvedPivotWorld = solvedPosition + (rotation * localPivot);
            return true;
        }

        Vector3 unsnappedPivotWorld = hitPoint + hitNormal * surfaceOffset;
        Vector3 rawObjectPosition = unsnappedPivotWorld - (rotation * localPivot);
        Vector3 finalObjectPosition = rawObjectPosition;
        Vector3 finalPivotWorld = unsnappedPivotWorld;

        if (isMagnetMode)
        {
            if (TryGetMagnetSolvedTransform(hit, selected.prefab, rotation, localPivot, out finalObjectPosition, out finalPivotWorld))
            {
                solvedPivotWorld = finalPivotWorld;
                solvedPosition = finalObjectPosition;
                return true;
            }

            finalObjectPosition = SnapObjectPositionToMagnetGrid(rawObjectPosition);
            finalPivotWorld = finalObjectPosition + (rotation * localPivot);
        }

        solvedPivotWorld = finalPivotWorld;
        solvedPosition = finalObjectPosition;
        return true;
    }

    private bool TryGetMagnetSolvedTransform(RaycastHit hit, GameObject previewPrefab, Quaternion previewRot, Vector3 previewLocalPivot, out Vector3 solvedObjectPosition, out Vector3 solvedPivotWorld)
    {
        solvedObjectPosition = Vector3.zero;
        solvedPivotWorld = Vector3.zero;

        if (hit.collider != null && TryGetPlacedObjectFromCollider(hit.collider, out PlacedObjectData placedTarget) && placedTarget != null && placedTarget.root != null)
        {
            Vector3 surfaceNormal = hit.normal.sqrMagnitude > 0.0001f ? hit.normal.normalized : Vector3.up;

            if (TryGetPrefabFaceLocalPoints(previewPrefab, previewRot, -surfaceNormal, out List<Vector3> sourceFacePoints) &&
                TryGetPlacedObjectFaceWorldPoints(placedTarget.root, surfaceNormal, out List<Vector3> targetFacePoints) &&
                sourceFacePoints.Count > 0 && targetFacePoints.Count > 0)
            {
                Vector3 sourceLocalSnapPoint = ChooseBestSourceLocalSnapPoint(sourceFacePoints, previewLocalPivot);
                Vector3 expectedWorldPoint = hit.point + (surfaceNormal * magnetSurfaceContactOffset);
                Vector3 targetWorldSnapPoint = ChooseBestTargetWorldSnapPoint(targetFacePoints, expectedWorldPoint);

                solvedObjectPosition = targetWorldSnapPoint - (previewRot * sourceLocalSnapPoint);
                solvedPivotWorld = solvedObjectPosition + (previewRot * previewLocalPivot);
                return true;
            }
        }

        Vector3 rawPivotWorld = hit.point + hit.normal * surfaceOffset;
        solvedObjectPosition = SnapObjectPositionToMagnetGrid(rawPivotWorld - (previewRot * previewLocalPivot));
        solvedPivotWorld = solvedObjectPosition + (previewRot * previewLocalPivot);
        return true;
    }

    private Vector3 SnapObjectPositionToMagnetGrid(Vector3 worldPosition)
    {
        float step = Mathf.Max(0.0001f, magnetGridSize);

        worldPosition.x = Mathf.Round(worldPosition.x / step) * step;
        worldPosition.z = Mathf.Round(worldPosition.z / step) * step;

        return worldPosition;
    }

    private bool TryResolvePlacementPivotLocal(GameObject prefab, Quaternion rotation, out Vector3 localPivot)
    {
        localPivot = Vector3.zero;

        if (!TryGetSupportLocalPoints(prefab, rotation, out List<Vector3> supportPoints))
            return false;

        if (supportPoints == null || supportPoints.Count == 0)
            return false;

        Vector3 bottomCenter = GetBottomCenterPivot(supportPoints);

        if (hasCustomPlacementPivot)
        {
            int bestIndex = -1;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < supportPoints.Count; i++)
            {
                float d = (supportPoints[i] - currentLocalPlacementPivot).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    bestIndex = i;
                }
            }

            if (bestIndex >= 0)
            {
                localPivot = supportPoints[bestIndex];
                previewResolvedLocalPivot = localPivot;
                currentLocalPlacementPivot = localPivot;
                return true;
            }
        }

        localPivot = bottomCenter;
        previewResolvedLocalPivot = localPivot;
        currentLocalPlacementPivot = localPivot;
        return true;
    }

    private bool TryGetNearestSupportPivotFromDelta(Vector3 worldDelta, Quaternion rotation, out Vector3 chosenPivot)
    {
        chosenPivot = Vector3.zero;

        PlaceableDefinition selected = GetSelectedPlaceable();
        if (selected == null || selected.prefab == null)
            return false;

        if (!TryGetSupportLocalPoints(selected.prefab, rotation, out List<Vector3> supportPoints))
            return false;

        if (supportPoints == null || supportPoints.Count == 0)
            return false;

        Vector3 bottomCenter = GetBottomCenterPivot(supportPoints);
        Vector3 flatDelta = Vector3.ProjectOnPlane(worldDelta, Vector3.up);

        float maxRadius = 0f;
        List<Vector3> candidateVectors = new List<Vector3>(supportPoints.Count);

        for (int i = 0; i < supportPoints.Count; i++)
        {
            Vector3 worldCandidate = rotation * (supportPoints[i] - bottomCenter);
            worldCandidate = Vector3.ProjectOnPlane(worldCandidate, Vector3.up);
            candidateVectors.Add(worldCandidate);

            float mag = worldCandidate.magnitude;
            if (mag > maxRadius)
                maxRadius = mag;
        }

        if (flatDelta.magnitude < pivotAdjustWorldThreshold)
        {
            chosenPivot = bottomCenter;
            return true;
        }

        Vector3 desired = maxRadius > 0.0001f ? Vector3.ClampMagnitude(flatDelta, maxRadius) : Vector3.zero;

        float bestDistance = desired.sqrMagnitude;
        chosenPivot = bottomCenter;

        for (int i = 0; i < supportPoints.Count; i++)
        {
            float d = (candidateVectors[i] - desired).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                chosenPivot = supportPoints[i];
            }
        }

        return true;
    }

    private Vector3 GetBottomCenterPivot(List<Vector3> supportPoints)
    {
        if (supportPoints == null || supportPoints.Count == 0)
            return Vector3.zero;

        Vector3 sum = Vector3.zero;
        for (int i = 0; i < supportPoints.Count; i++)
            sum += supportPoints[i];

        return sum / supportPoints.Count;
    }

    private bool IsBottomCenterPivot(Vector3 candidatePivot, Quaternion rotation)
    {
        PlaceableDefinition selected = GetSelectedPlaceable();
        if (selected == null || selected.prefab == null)
            return true;

        if (!TryGetSupportLocalPoints(selected.prefab, rotation, out List<Vector3> supportPoints))
            return true;

        Vector3 bottomCenter = GetBottomCenterPivot(supportPoints);
        return (candidatePivot - bottomCenter).sqrMagnitude <= 0.000001f;
    }

    private void EnsurePlacementPivotIndicatorInstance()
    {
        if (placementPivotIndicatorInstance != null || placementPivotIndicatorPrefab == null)
            return;

        placementPivotIndicatorInstance = Instantiate(placementPivotIndicatorPrefab, Vector3.zero, Quaternion.identity);
        placementPivotIndicatorInstance.name = placementPivotIndicatorPrefab.name + "_PlacementPivotIndicator";
        placementPivotIndicatorInitialScale = placementPivotIndicatorInstance.transform.localScale;
        placementPivotIndicatorInstance.SetActive(false);
    }

    private void SetPlacementPivotIndicatorVisible(bool visible)
    {
        if (placementPivotIndicatorInstance != null)
            placementPivotIndicatorInstance.SetActive(visible);
    }

    private void EnsurePushPointIndicatorInstance()
    {
        if (pushPointIndicatorInstance != null || pushPointIndicator == null)
            return;

        pushPointIndicatorInstance = Instantiate(pushPointIndicator, Vector3.zero, Quaternion.identity);
        pushPointIndicatorInstance.name = pushPointIndicator.name + "_RuntimePushIndicator";
        pushPointIndicatorInitialScale = pushPointIndicatorInstance.transform.localScale;
        pushPointIndicatorInstance.SetActive(false);
    }

    private void SetPushPointIndicatorVisible(bool visible)
    {
        EnsurePushPointIndicatorInstance();

        if (pushPointIndicatorInstance != null)
            pushPointIndicatorInstance.SetActive(visible);
    }

    private void UpdatePushPointIndicatorTransform(Vector3 position, Quaternion rotation)
    {
        EnsurePushPointIndicatorInstance();

        if (pushPointIndicatorInstance == null)
            return;

        pushPointIndicatorInstance.transform.position = position;
        pushPointIndicatorInstance.transform.rotation = rotation;
        pushPointIndicatorInstance.transform.localScale = pushPointIndicatorInitialScale;
    }

    private void UpdatePlacementPivotIndicator()
    {
        EnsurePlacementPivotIndicatorInstance();

        if (placementPivotIndicatorInstance == null)
            return;

        if (!canPlace || previewInstance == null || isPathMode || isPushMode || isEraseMode)
        {
            placementPivotIndicatorInstance.SetActive(false);
            return;
        }

        placementPivotIndicatorInstance.SetActive(true);
        placementPivotIndicatorInstance.transform.position = previewPivotWorld + (previewRotation * placementPivotIndicatorPositionOffset);
        placementPivotIndicatorInstance.transform.rotation = previewRotation * Quaternion.Euler(placementPivotIndicatorRotationOffset);

        if (drawPivotDebug)
            Debug.DrawLine(previewPosition, previewPivotWorld, Color.yellow);
    }


    private bool TryGetPlacedObjectFromCollider(Collider hitCollider, out PlacedObjectData placedData)
    {
        placedData = null;

        if (hitCollider == null)
            return false;

        Transform hitTransform = hitCollider.transform;

        for (int i = 0; i < placedObjects.Count; i++)
        {
            PlacedObjectData data = placedObjects[i];
            if (data == null || data.root == null)
                continue;

            if (hitTransform == data.root.transform || hitTransform.IsChildOf(data.root.transform))
            {
                placedData = data;
                return true;
            }
        }

        return false;
    }

    private Vector3 ChooseBestSourceLocalSnapPoint(List<Vector3> candidateLocalPoints, Vector3 preferredLocalPoint)
    {
        if (candidateLocalPoints == null || candidateLocalPoints.Count == 0)
            return preferredLocalPoint;

        int bestIndex = 0;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < candidateLocalPoints.Count; i++)
        {
            float d = (candidateLocalPoints[i] - preferredLocalPoint).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                bestIndex = i;
            }
        }

        return candidateLocalPoints[bestIndex];
    }

    private Vector3 ChooseBestTargetWorldSnapPoint(List<Vector3> candidateWorldPoints, Vector3 desiredWorldPoint)
    {
        if (candidateWorldPoints == null || candidateWorldPoints.Count == 0)
            return desiredWorldPoint;

        int bestIndex = 0;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < candidateWorldPoints.Count; i++)
        {
            float d = (candidateWorldPoints[i] - desiredWorldPoint).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                bestIndex = i;
            }
        }

        return candidateWorldPoints[bestIndex];
    }

    private bool TryGetPrefabFaceLocalPoints(GameObject prefab, Quaternion rotation, Vector3 worldFaceNormal, out List<Vector3> facePoints)
    {
        facePoints = new List<Vector3>();

        if (!TryGetPrefabLocalBounds(prefab, out Bounds localBounds))
            return false;

        Vector3 c = localBounds.center;
        Vector3 e = localBounds.extents;
        Vector3[] corners = new Vector3[8]
        {
            c + new Vector3(-e.x, -e.y, -e.z),
            c + new Vector3( e.x, -e.y, -e.z),
            c + new Vector3(-e.x, -e.y,  e.z),
            c + new Vector3( e.x, -e.y,  e.z),
            c + new Vector3(-e.x,  e.y, -e.z),
            c + new Vector3( e.x,  e.y, -e.z),
            c + new Vector3(-e.x,  e.y,  e.z),
            c + new Vector3( e.x,  e.y,  e.z)
        };

        Vector3 localFaceNormal = Quaternion.Inverse(rotation) * worldFaceNormal.normalized;
        if (localFaceNormal.sqrMagnitude < 0.0001f)
            localFaceNormal = Vector3.up;
        localFaceNormal.Normalize();

        float bestDot = float.NegativeInfinity;
        float[] dots = new float[corners.Length];
        for (int i = 0; i < corners.Length; i++)
        {
            dots[i] = Vector3.Dot(corners[i], localFaceNormal);
            if (dots[i] > bestDot)
                bestDot = dots[i];
        }

        const float faceTolerance = 0.0005f;
        for (int i = 0; i < corners.Length; i++)
        {
            if (Mathf.Abs(dots[i] - bestDot) <= faceTolerance)
                facePoints.Add(corners[i]);
        }

        if (facePoints.Count == 0)
            return false;

        Vector3 sum = Vector3.zero;
        for (int i = 0; i < facePoints.Count; i++)
            sum += facePoints[i];
        facePoints.Add(sum / facePoints.Count);
        return true;
    }

    private bool TryGetPlacedObjectFaceWorldPoints(GameObject root, Vector3 worldFaceNormal, out List<Vector3> facePoints)
    {
        facePoints = new List<Vector3>();

        if (root == null)
            return false;

        if (!TryGetGameObjectLocalBounds(root, out Bounds localBounds))
            return false;

        Vector3 c = localBounds.center;
        Vector3 e = localBounds.extents;
        Vector3[] localCorners = new Vector3[8]
        {
            c + new Vector3(-e.x, -e.y, -e.z),
            c + new Vector3( e.x, -e.y, -e.z),
            c + new Vector3(-e.x, -e.y,  e.z),
            c + new Vector3( e.x, -e.y,  e.z),
            c + new Vector3(-e.x,  e.y, -e.z),
            c + new Vector3( e.x,  e.y, -e.z),
            c + new Vector3(-e.x,  e.y,  e.z),
            c + new Vector3( e.x,  e.y,  e.z)
        };

        Vector3 normal = worldFaceNormal.sqrMagnitude > 0.0001f ? worldFaceNormal.normalized : Vector3.up;

        float bestDot = float.NegativeInfinity;
        Vector3[] worldCorners = new Vector3[localCorners.Length];
        float[] dots = new float[localCorners.Length];

        for (int i = 0; i < localCorners.Length; i++)
        {
            worldCorners[i] = root.transform.TransformPoint(localCorners[i]);
            dots[i] = Vector3.Dot(worldCorners[i], normal);
            if (dots[i] > bestDot)
                bestDot = dots[i];
        }

        const float faceTolerance = 0.0005f;
        for (int i = 0; i < worldCorners.Length; i++)
        {
            if (Mathf.Abs(dots[i] - bestDot) <= faceTolerance)
                facePoints.Add(worldCorners[i]);
        }

        if (facePoints.Count == 0)
            return false;

        Vector3 sum = Vector3.zero;
        for (int i = 0; i < facePoints.Count; i++)
            sum += facePoints[i];
        facePoints.Add(sum / facePoints.Count);
        return true;
    }

    private Vector3 GetBestMagnetPivotWorld(Vector3 basePivotWorld, GameObject previewPrefab, Quaternion previewRot, Vector3 previewLocalPivot)
    {
        Vector3 baseObjectPosition = basePivotWorld - (previewRot * previewLocalPivot);
        Vector3 snappedObjectPosition = SnapObjectPositionToMagnetGrid(baseObjectPosition);
        return snappedObjectPosition + (previewRot * previewLocalPivot);
    }


    private bool TryGetNearestGridMagnetPoint(Vector3 basePivotWorld, GameObject previewPrefab, Quaternion previewRot, Vector3 previewLocalPivot, out Vector3 snappedPivotWorld, out float snappedDistance)
    {
        Vector3 baseObjectPosition = basePivotWorld - (previewRot * previewLocalPivot);
        Vector3 snappedObjectPosition = SnapObjectPositionToMagnetGrid(baseObjectPosition);

        snappedPivotWorld = snappedObjectPosition + (previewRot * previewLocalPivot);
        snappedDistance = Vector3.Distance(basePivotWorld, snappedPivotWorld);

        return magnetGridSize > 0.0001f;
    }


    private bool TrySnapWorldPointToGrid(Vector3 worldPoint, out Vector3 snappedWorldPoint, out float snapDistance)
    {
        snappedWorldPoint = SnapObjectPositionToMagnetGrid(worldPoint);
        snapDistance = Vector3.Distance(worldPoint, snappedWorldPoint);
        return magnetGridSize > 0.0001f;
    }

    private bool TryGetNearestPlacedObjectMagnetPoint(Vector3 basePivotWorld, out Vector3 snappedPivotWorld, out float snappedDistance)
    {
        snappedPivotWorld = Vector3.zero;
        snappedDistance = float.MaxValue;

        bool found = false;

        for (int i = 0; i < placedObjects.Count; i++)
        {
            PlacedObjectData data = placedObjects[i];
            if (data == null || data.root == null)
                continue;

            if (!TryGetPlacedObjectSupportWorldPoints(data.root, out List<Vector3> supportPoints))
                continue;

            for (int j = 0; j < supportPoints.Count; j++)
            {
                float distance = Vector3.Distance(basePivotWorld, supportPoints[j]);
                if (distance < snappedDistance)
                {
                    snappedDistance = distance;
                    snappedPivotWorld = supportPoints[j];
                    found = true;
                }
            }
        }

        return found;
    }

    private bool TryGetPlacedObjectSupportWorldPoints(GameObject root, out List<Vector3> supportPoints)
    {
        supportPoints = new List<Vector3>();

        if (root == null)
            return false;

        if (!TryGetGameObjectLocalBounds(root, out Bounds localBounds))
            return false;

        Quaternion worldRotation = root.transform.rotation;
        Vector3 worldPosition = root.transform.position;

        Vector3 c = localBounds.center;
        Vector3 e = localBounds.extents;

        Vector3[] corners = new Vector3[8]
        {
            c + new Vector3(-e.x, -e.y, -e.z),
            c + new Vector3( e.x, -e.y, -e.z),
            c + new Vector3(-e.x, -e.y,  e.z),
            c + new Vector3( e.x, -e.y,  e.z),
            c + new Vector3(-e.x,  e.y, -e.z),
            c + new Vector3( e.x,  e.y, -e.z),
            c + new Vector3(-e.x,  e.y,  e.z),
            c + new Vector3( e.x,  e.y,  e.z)
        };

        float minWorldY = float.MaxValue;
        Vector3[] worldCorners = new Vector3[corners.Length];

        for (int i = 0; i < corners.Length; i++)
        {
            worldCorners[i] = worldPosition + (worldRotation * corners[i]);
            if (worldCorners[i].y < minWorldY)
                minWorldY = worldCorners[i].y;
        }

        const float supportTolerance = 0.0005f;
        for (int i = 0; i < worldCorners.Length; i++)
        {
            if (Mathf.Abs(worldCorners[i].y - minWorldY) <= supportTolerance)
                supportPoints.Add(worldCorners[i]);
        }

        if (supportPoints.Count == 0)
            return false;

        Vector3 sum = Vector3.zero;
        for (int i = 0; i < supportPoints.Count; i++)
            sum += supportPoints[i];

        supportPoints.Add(sum / supportPoints.Count);
        return true;
    }

    private bool TryGetGameObjectWorldBounds(GameObject target, out Bounds bounds)
    {
        bounds = default;

        if (target == null)
            return false;

        bool found = false;

        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        if (renderers != null && renderers.Length > 0)
        {
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            found = true;
        }
        else
        {
            Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
            if (colliders != null && colliders.Length > 0)
            {
                bounds = colliders[0].bounds;
                for (int i = 1; i < colliders.Length; i++)
                    bounds.Encapsulate(colliders[i].bounds);
                found = true;
            }
        }

        return found;
    }

    private bool TryGetGameObjectLocalBounds(GameObject target, out Bounds localBounds)
    {
        localBounds = default;

        if (target == null)
            return false;

        bool found = false;

        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Bounds rendererLocalBounds = TransformWorldBoundsToLocalBounds(target.transform, renderers[i].bounds);
            if (!found)
            {
                localBounds = rendererLocalBounds;
                found = true;
            }
            else
            {
                localBounds.Encapsulate(rendererLocalBounds.min);
                localBounds.Encapsulate(rendererLocalBounds.max);
            }
        }

        if (found)
            return true;

        Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            Bounds colliderLocalBounds = TransformWorldBoundsToLocalBounds(target.transform, colliders[i].bounds);
            if (!found)
            {
                localBounds = colliderLocalBounds;
                found = true;
            }
            else
            {
                localBounds.Encapsulate(colliderLocalBounds.min);
                localBounds.Encapsulate(colliderLocalBounds.max);
            }
        }

        return found;
    }

    private Bounds TransformWorldBoundsToLocalBounds(Transform root, Bounds worldBounds)
    {
        Vector3 min = worldBounds.min;
        Vector3 max = worldBounds.max;

        Vector3[] worldCorners = new Vector3[8]
        {
            new Vector3(min.x, min.y, min.z),
            new Vector3(max.x, min.y, min.z),
            new Vector3(min.x, min.y, max.z),
            new Vector3(max.x, min.y, max.z),
            new Vector3(min.x, max.y, min.z),
            new Vector3(max.x, max.y, min.z),
            new Vector3(min.x, max.y, max.z),
            new Vector3(max.x, max.y, max.z)
        };

        Vector3 first = root.InverseTransformPoint(worldCorners[0]);
        Bounds localBounds = new Bounds(first, Vector3.zero);

        for (int i = 1; i < worldCorners.Length; i++)
            localBounds.Encapsulate(root.InverseTransformPoint(worldCorners[i]));

        return localBounds;
    }

    private bool TryGetSupportLocalPoints(GameObject prefab, Quaternion rotation, out List<Vector3> supportPoints)
    {
        supportPoints = new List<Vector3>();

        if (!TryGetPrefabLocalBounds(prefab, out Bounds localBounds))
            return false;

        Vector3 c = localBounds.center;
        Vector3 e = localBounds.extents;

        Vector3[] corners = new Vector3[8]
        {
            c + new Vector3(-e.x, -e.y, -e.z),
            c + new Vector3( e.x, -e.y, -e.z),
            c + new Vector3(-e.x, -e.y,  e.z),
            c + new Vector3( e.x, -e.y,  e.z),
            c + new Vector3(-e.x,  e.y, -e.z),
            c + new Vector3( e.x,  e.y, -e.z),
            c + new Vector3(-e.x,  e.y,  e.z),
            c + new Vector3( e.x,  e.y,  e.z)
        };

        float minWorldY = float.MaxValue;
        Vector3[] rotated = new Vector3[8];

        for (int i = 0; i < corners.Length; i++)
        {
            rotated[i] = rotation * corners[i];
            if (rotated[i].y < minWorldY)
                minWorldY = rotated[i].y;
        }

        const float supportTolerance = 0.0005f;
        for (int i = 0; i < corners.Length; i++)
        {
            if (Mathf.Abs(rotated[i].y - minWorldY) <= supportTolerance)
                supportPoints.Add(corners[i]);
        }

        return supportPoints.Count > 0;
    }

    private bool TryGetPrefabLocalBounds(GameObject prefab, out Bounds localBounds)
    {
        localBounds = default;

        if (prefab == null)
            return false;

        GameObject temp = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        temp.hideFlags = HideFlags.HideAndDontSave;

        bool found = false;
        Bounds aggregate = new Bounds(temp.transform.position, Vector3.zero);

        Renderer[] renderers = temp.GetComponentsInChildren<Renderer>(true);
        if (renderers != null && renderers.Length > 0)
        {
            aggregate = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                aggregate.Encapsulate(renderers[i].bounds);
            found = true;
        }
        else
        {
            Collider[] colliders = temp.GetComponentsInChildren<Collider>(true);
            if (colliders != null && colliders.Length > 0)
            {
                aggregate = colliders[0].bounds;
                for (int i = 1; i < colliders.Length; i++)
                    aggregate.Encapsulate(colliders[i].bounds);
                found = true;
            }
        }

        if (found)
            localBounds = new Bounds(temp.transform.InverseTransformPoint(aggregate.center), aggregate.size);

        Destroy(temp);
        return found;
    }

    private void HandlePlacement()
    {
        if (!IsPlaceRequestedThisFrame())
            return;

        if (IsBuildInputBlocked())
        {
            if (debugLogs)
                Debug.Log("[DominoSandboxBuilder] Sol tık build input block nedeniyle iptal edildi.");
            return;
        }

        if (!canPlace)
            return;

        PlaceSelectedObject();
    }

    private void PlaceSelectedObject()
    {
        PlaceableDefinition selected = GetSelectedPlaceable();
        if (selected == null || selected.prefab == null)
            return;

        GameObject spawned = Instantiate(selected.prefab, previewPosition, previewRotation);
        spawned.name = string.IsNullOrWhiteSpace(selected.id)
            ? $"{selected.prefab.name}_{placedObjects.Count}"
            : $"{selected.id}_{placedObjects.Count}";

        Rigidbody[] rbs = spawned.GetComponentsInChildren<Rigidbody>(true);
        foreach (Rigidbody rb in rbs)
            ConfigurePlacedStaticBody(rb);

        Color placedColor = currentPlaceableColor;

        Renderer[] spawnedRenderers = spawned.GetComponentsInChildren<Renderer>(true);

        if (selected.supportsColorOverride && selected.baseMaterial != null)
        {
            ApplySharedMaterialAndColorOverride(spawnedRenderers, selected.baseMaterial, placedColor);
        }
        else if (optimizePlacedRenderers)
        {
            for (int i = 0; i < spawnedRenderers.Length; i++)
                OptimizeRendererForDomino(spawnedRenderers[i]);
        }

        placedObjects.Add(new PlacedObjectData
        {
            root = spawned,
            definitionIndex = selectedPlaceableIndex,
            placedColor = placedColor
        });

        chainPhysicsActivated = false;
        MarkSnapshotDirty();

        if (saveSnapshotOnEveryBuildChange)
            SaveSnapshotNow();

        if (debugLogs)
            Debug.Log($"[DominoSandboxBuilder] Obje yerleştirildi. Selected: {selected.id} Count={placedObjects.Count}");
    }

    private void TryEraseObjectUnderCursor()
    {
        if (buildCamera == null || pointAction == null || pointAction.action == null)
            return;

        Vector2 screenPos = pointAction.action.ReadValue<Vector2>();
        Ray ray = buildCamera.ScreenPointToRay(screenPos);

        if (drawRay)
            Debug.DrawRay(ray.origin, ray.direction * maxRayDistance, Color.red);

        if (!Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, eraseMask, QueryTriggerInteraction.Ignore))
            return;

        GameObject placedRoot = FindPlacedRoot(hit.collider.transform);
        if (placedRoot == null)
            return;

        RemovePlacedObject(placedRoot);
    }

    private GameObject FindPlacedRoot(Transform hitTransform)
    {
        if (hitTransform == null)
            return null;

        Transform current = hitTransform;

        while (current != null)
        {
            for (int i = 0; i < placedObjects.Count; i++)
            {
                if (placedObjects[i] != null && placedObjects[i].root == current.gameObject)
                    return current.gameObject;
            }

            current = current.parent;
        }

        return null;
    }

    private void RemovePlacedObject(GameObject root)
    {
        if (root == null)
            return;

        for (int i = placedObjects.Count - 1; i >= 0; i--)
        {
            if (placedObjects[i] != null && placedObjects[i].root == root)
            {
                placedObjects.RemoveAt(i);
                break;
            }
        }

        RemoveObjectFromPathSegments(root);

        Destroy(root);
        chainPhysicsActivated = false;
        MarkSnapshotDirty();

        if (saveSnapshotOnEveryBuildChange)
            SaveSnapshotNow();

        if (debugLogs)
            Debug.Log("[DominoSandboxBuilder] Obje silindi.");
    }

    private void RemoveObjectFromPathSegments(GameObject root)
    {
        if (root == null)
            return;

        for (int i = pathSegments.Count - 1; i >= 0; i--)
        {
            PathSegmentData seg = pathSegments[i];
            if (seg == null)
                continue;

            seg.spawnedObjects.Remove(root);

            if (seg.spawnedObjects.Count == 0)
                pathSegments.RemoveAt(i);
        }

        currentPathObjects.Remove(root);
    }

    public void StartDominoChain()
    {
        List<PlacedObjectData> chainObjects = new List<PlacedObjectData>();

        for (int i = 0; i < placedObjects.Count; i++)
        {
            PlacedObjectData data = placedObjects[i];
            if (data == null || data.root == null)
                continue;

            if (data.definitionIndex < 0 || data.definitionIndex >= placeables.Count)
                continue;

            PlaceableDefinition def = placeables[data.definitionIndex];
            if (def != null && def.includeInDominoChain)
                chainObjects.Add(data);
        }

        if (chainObjects.Count < 2)
        {
            Debug.LogWarning("Domino zinciri için en az 2 adet zincire dahil placeable lazım.");
            return;
        }

        for (int i = 0; i < chainObjects.Count; i++)
        {
            if (chainObjects[i].root == null)
                continue;

            Rigidbody[] rbs = chainObjects[i].root.GetComponentsInChildren<Rigidbody>(true);
            foreach (Rigidbody rb in rbs)
                ConfigureDynamicBody(rb);
        }

        GameObject first = chainObjects[0].root;
        GameObject second = chainObjects[1].root;

        if (first == null || second == null)
            return;

        Rigidbody firstRb = first.GetComponent<Rigidbody>();
        if (firstRb == null)
            firstRb = first.GetComponentInChildren<Rigidbody>();

        if (firstRb == null)
        {
            Debug.LogError("İlk zincir objesinde Rigidbody yok.");
            return;
        }

        Vector3 dirToSecond = second.transform.position - first.transform.position;
        dirToSecond.y = 0f;

        if (dirToSecond.sqrMagnitude < 0.0001f)
        {
            Debug.LogWarning("İlk iki zincir objesi neredeyse aynı noktada.");
            return;
        }

        dirToSecond.Normalize();

        Collider firstCol = first.GetComponent<Collider>();
        if (firstCol == null)
            firstCol = first.GetComponentInChildren<Collider>();

        float height = 1f;
        if (firstCol != null)
            height = firstCol.bounds.size.y;

        Vector3 forcePoint = firstRb.worldCenterOfMass + Vector3.up * (height * 0.35f);

        firstRb.AddForceAtPosition(dirToSecond * pushForce, forcePoint, ForceMode.Impulse);
        chainPhysicsActivated = true;
    }

    private void HandleSnapshotResetInput()
    {
        if (!WasPressedThisFrame(resetSnapshotAction))
            return;

        RestoreLastSnapshot();
    }

    private void HandleAutoSnapshot()
    {
        if (!enableAutoSnapshot)
            return;

        if (!snapshotDirty)
            return;

        if (Time.time < nextAutoSnapshotTime)
            return;

        SaveSnapshotNow();
    }

    private void MarkSnapshotDirty()
    {
        snapshotDirty = true;
        nextAutoSnapshotTime = Time.time + autoSnapshotInterval;
    }

    public void SaveSnapshotNow()
    {
        savedSnapshot.Clear();

        for (int i = 0; i < placedObjects.Count; i++)
        {
            PlacedObjectData data = placedObjects[i];
            if (data == null || data.root == null)
                continue;

            savedSnapshot.Add(new PlacedObjectSnapshot
            {
                definitionIndex = data.definitionIndex,
                position = data.root.transform.position,
                rotation = data.root.transform.rotation,
                color = data.placedColor
            });
        }

        snapshotDirty = false;
        nextAutoSnapshotTime = Time.time + autoSnapshotInterval;

        if (debugLogs)
            Debug.Log($"[DominoSandboxBuilder] Snapshot kaydedildi. Count={savedSnapshot.Count}");
    }

    public void RestoreLastSnapshot()
    {
        if (isClearing)
            return;

        if (savedSnapshot.Count == 0)
        {
            Debug.LogWarning("[DominoSandboxBuilder] Geri dönülecek kayıtlı snapshot yok.");
            return;
        }

        ClearCurrentPlacedObjectsImmediate();
        ClearPathPreviewGhosts();

        chainPhysicsActivated = false;
        pathPoints.Clear();
        pathPreviewPositions.Clear();
        pathPreviewRotations.Clear();
        pathSegments.Clear();
        currentPathObjects.Clear();

        for (int i = 0; i < savedSnapshot.Count; i++)
            SpawnFromSnapshot(savedSnapshot[i], i);

        snapshotDirty = false;
        nextAutoSnapshotTime = Time.time + autoSnapshotInterval;

        SetPushPointIndicatorVisible(false);

        if (debugLogs)
            Debug.Log($"[DominoSandboxBuilder] Snapshot geri yüklendi. Count={placedObjects.Count}");
    }

    public void ForgetSavedStateAndClearAll()
    {
        if (isClearing)
            return;

        StartCoroutine(ClearAllSequentialRoutine());
    }

    private IEnumerator ClearAllSequentialRoutine()
    {
        isClearing = true;

        savedSnapshot.Clear();
        snapshotDirty = false;
        chainPhysicsActivated = false;
        pathPoints.Clear();
        pathPreviewPositions.Clear();
        pathPreviewRotations.Clear();
        pathSegments.Clear();
        ClearPathPreviewGhosts();

        SetPushPointIndicatorVisible(false);

        for (int i = placedObjects.Count - 1; i >= 0; i--)
        {
            if (placedObjects[i] != null && placedObjects[i].root != null)
                Destroy(placedObjects[i].root);

            placedObjects.RemoveAt(i);

            if (clearDestroyDelay > 0f)
                yield return new WaitForSeconds(clearDestroyDelay);
            else
                yield return null;
        }

        currentPathObjects.Clear();
        nextAutoSnapshotTime = Time.time + autoSnapshotInterval;
        isClearing = false;

        if (debugLogs)
            Debug.Log("[DominoSandboxBuilder] Tüm taşlar temizlendi ve kayıtlı durum unutuldu.");
    }

    private void ClearCurrentPlacedObjectsImmediate()
    {
        for (int i = placedObjects.Count - 1; i >= 0; i--)
        {
            if (placedObjects[i] != null && placedObjects[i].root != null)
                Destroy(placedObjects[i].root);
        }

        placedObjects.Clear();
        currentPathObjects.Clear();
        pathSegments.Clear();
    }

    private void SpawnFromSnapshot(PlacedObjectSnapshot snapshot, int index)
    {
        if (snapshot.definitionIndex < 0 || snapshot.definitionIndex >= placeables.Count)
            return;

        PlaceableDefinition def = placeables[snapshot.definitionIndex];
        if (def == null || def.prefab == null)
            return;

        GameObject spawned = Instantiate(def.prefab, snapshot.position, snapshot.rotation);
        spawned.name = string.IsNullOrWhiteSpace(def.id)
            ? $"{def.prefab.name}_{index}"
            : $"{def.id}_{index}";

        Rigidbody[] rbs = spawned.GetComponentsInChildren<Rigidbody>(true);
        foreach (Rigidbody rb in rbs)
            ConfigurePlacedStaticBody(rb);

        Renderer[] spawnedRenderers = spawned.GetComponentsInChildren<Renderer>(true);

        if (def.supportsColorOverride && def.baseMaterial != null)
        {
            ApplySharedMaterialAndColorOverride(spawnedRenderers, def.baseMaterial, snapshot.color);
        }
        else if (optimizePlacedRenderers)
        {
            for (int i = 0; i < spawnedRenderers.Length; i++)
                OptimizeRendererForDomino(spawnedRenderers[i]);
        }

        placedObjects.Add(new PlacedObjectData
        {
            root = spawned,
            definitionIndex = snapshot.definitionIndex,
            placedColor = snapshot.color
        });
    }

    public void SelectPlaceableByIndex(int index)
    {
        if (placeables == null || placeables.Count == 0)
            return;

        if (index < 0 || index >= placeables.Count)
        {
            Debug.LogWarning($"[DominoSandboxBuilder] Geçersiz placeable index: {index}");
            return;
        }

        selectedPlaceableIndex = index;
        RebuildPreview();

        if (isPathMode)
            UpdatePathPreview();
    }

    public void SelectPlaceableById(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || placeables == null)
            return;

        for (int i = 0; i < placeables.Count; i++)
        {
            if (placeables[i] != null && placeables[i].id == id)
            {
                SelectPlaceableByIndex(i);
                return;
            }
        }

        Debug.LogWarning($"[DominoSandboxBuilder] Placeable id bulunamadı: {id}");
    }

    public void SetDominoColor(Color newColor)
    {
        currentPlaceableColor = newColor;

        if (isPathMode)
            UpdatePathPreview();
        else
            UpdatePreviewMaterialColor();
    }

    public void SetDominoColorFromRGB(float r, float g, float b)
    {
        currentPlaceableColor = new Color(
            Mathf.Clamp01(r),
            Mathf.Clamp01(g),
            Mathf.Clamp01(b),
            1f
        );

        if (isPathMode)
            UpdatePathPreview();
        else
            UpdatePreviewMaterialColor();
    }

    public Color GetCurrentDominoColor()
    {
        return currentPlaceableColor;
    }

    public bool IsEraseMode()
    {
        return isEraseMode;
    }

    private void UpdatePreviewMaterialColor()
    {
        PlaceableDefinition selected = GetSelectedPlaceable();
        if (previewRuntimeMaterial == null || selected == null)
            return;

        if (!selected.supportsColorOverride)
            return;

        SetPreviewMaterialColorSafe(previewRuntimeMaterial, currentPlaceableColor);
    }

    private void SetMaterialColor(Material mat, Color color)
    {
        if (mat == null)
            return;

        if (mat.HasProperty(baseColorProperty))
            mat.SetColor(baseColorProperty, color);
        else if (mat.HasProperty(colorPropertyFallback))
            mat.SetColor(colorPropertyFallback, color);
        else
            Debug.LogWarning($"[DominoSandboxBuilder] Material üzerinde ne {baseColorProperty} ne de {colorPropertyFallback} var.");
    }

    private void SetPreviewMaterialColorSafe(Material mat, Color color)
    {
        if (mat == null)
            return;

        Color finalColor = color;

        if (mat.HasProperty(baseColorProperty))
        {
            Color oldColor = mat.GetColor(baseColorProperty);
            finalColor.a = oldColor.a;
            mat.SetColor(baseColorProperty, finalColor);
        }
        else if (mat.HasProperty(colorPropertyFallback))
        {
            Color oldColor = mat.GetColor(colorPropertyFallback);
            finalColor.a = oldColor.a;
            mat.SetColor(colorPropertyFallback, finalColor);
        }
        else
        {
            Debug.LogWarning($"[DominoSandboxBuilder] Preview material üzerinde ne {baseColorProperty} ne de {colorPropertyFallback} var.");
        }
    }

    private void ApplyMaterialToRenderers(Renderer[] renderers, Material mat)
    {
        if (renderers == null || mat == null)
            return;

        foreach (Renderer rend in renderers)
        {
            if (rend == null)
                continue;

            int matCount = rend.sharedMaterials != null && rend.sharedMaterials.Length > 0
                ? rend.sharedMaterials.Length
                : 1;

            Material[] mats = new Material[matCount];
            for (int i = 0; i < matCount; i++)
                mats[i] = mat;

            rend.sharedMaterials = mats;
        }
    }

    private void ApplySharedMaterialAndColorOverride(Renderer[] renderers, Material sharedMat, Color color)
    {
        if (renderers == null || sharedMat == null)
            return;

        Material cachedVariant = GetOrCreateColoredSharedMaterial(sharedMat, color);

        foreach (Renderer rend in renderers)
        {
            if (rend == null)
                continue;

            int matCount = rend.sharedMaterials != null && rend.sharedMaterials.Length > 0
                ? rend.sharedMaterials.Length
                : 1;

            Material[] mats = new Material[matCount];
            for (int i = 0; i < matCount; i++)
                mats[i] = cachedVariant;

            rend.sharedMaterials = mats;

            if (optimizePlacedRenderers)
                OptimizeRendererForDomino(rend);
        }
    }

    private Material GetOrCreateColoredSharedMaterial(Material baseMat, Color color)
    {
        if (baseMat == null)
            return null;

        string key = GetMaterialCacheKey(baseMat, color);

        if (runtimeMaterialCache.TryGetValue(key, out Material cached) && cached != null)
            return cached;

        Material runtimeMat = new Material(baseMat);
        runtimeMat.name = $"{baseMat.name}_Runtime_{ColorUtility.ToHtmlStringRGBA(color)}";
        runtimeMat.enableInstancing = true;

        SetMaterialColor(runtimeMat, color);

        runtimeMaterialCache[key] = runtimeMat;
        return runtimeMat;
    }

    private string GetMaterialCacheKey(Material baseMat, Color color)
    {
        return baseMat.GetInstanceID() + "_" + ColorUtility.ToHtmlStringRGBA(color);
    }

    private void OptimizeRendererForDomino(Renderer rend)
    {
        if (rend == null)
            return;

        if (disablePlacedShadowCasting)
            rend.shadowCastingMode = ShadowCastingMode.Off;

        if (disablePlacedReceiveShadows)
            rend.receiveShadows = false;

        if (disableLightProbes)
            rend.lightProbeUsage = LightProbeUsage.Off;

        if (disableReflectionProbes)
            rend.reflectionProbeUsage = ReflectionProbeUsage.Off;

        if (disableMotionVectors)
            rend.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

        if (disableDynamicOcclusion)
            rend.allowOcclusionWhenDynamic = false;
    }

    private bool IsBuildInputBlocked()
    {
        if (isEraseMode || isPushMode || isPathMode || isClearing)
            return true;

        return IsCommonInputBlocked();
    }

    private bool IsCommonInputBlocked()
    {
        if (IsPressed(holdRightMouseAction))
            return true;

        if (IsPressed(holdMiddleMouseAction))
            return true;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return true;

        return false;
    }

    private void SetPreviewVisible(bool visible)
    {
        if (previewRenderers == null)
            return;

        foreach (Renderer rend in previewRenderers)
            rend.enabled = visible;
    }

    public void ClearPathPoints()
    {
        ClearPathSegments();
        currentPathObjects.Clear();
        pathPoints.Clear();
        pathPreviewPositions.Clear();
        pathPreviewRotations.Clear();
        ClearPathPreviewGhosts();
        SetPreviewVisible(false);

        if (debugLogs)
            Debug.Log("[DominoSandboxBuilder] Path points cleared.");
    }

    private void OnDrawGizmos()
    {
        if (!drawPathPoints)
            return;

        if (!isPathMode)
            return;

        if (pathPoints == null || pathPoints.Count == 0)
            return;

        Gizmos.color = pathPointColor;

        for (int i = 0; i < pathPoints.Count; i++)
            Gizmos.DrawSphere(pathPoints[i], 0.08f);

        if (useSmoothSplinePath && pathPoints.Count >= 2)
        {
            List<Vector3> sampled = SampleCatmullRomPolyline(pathPoints, splineSubdivisionsPerSegment);
            Gizmos.color = pathLineColor;

            for (int i = 1; i < sampled.Count; i++)
                Gizmos.DrawLine(sampled[i - 1], sampled[i]);
        }
        else
        {
            Gizmos.color = pathLineColor;

            for (int i = 0; i < pathPoints.Count - 1; i++)
                Gizmos.DrawLine(pathPoints[i], pathPoints[i + 1]);
        }

        if (Application.isPlaying && TryGetPlacementPointFromCursor(out Vector3 hoverPoint))
        {
            Gizmos.DrawLine(pathPoints[pathPoints.Count - 1], hoverPoint);
            Gizmos.DrawSphere(hoverPoint, 0.06f);
        }

        if (Application.isPlaying && showPathPreview && pathPreviewPositions != null && pathPreviewPositions.Count > 0)
        {
            Gizmos.color = Color.yellow;

            for (int i = 0; i < pathPreviewPositions.Count; i++)
                Gizmos.DrawWireCube(pathPreviewPositions[i], new Vector3(0.05f, 0.1f, 0.05f));
        }
    }

    private static void EnableAction(InputActionReference actionRef)
    {
        actionRef?.action?.Enable();
    }

    private static void DisableAction(InputActionReference actionRef)
    {
        actionRef?.action?.Disable();
    }

    private bool IsPlaceRequestedThisFrame()
    {
        return WasPressedThisFrame(placeAction);
    }

    private static bool WasPressedThisFrame(InputActionReference actionRef)
    {
        return actionRef != null &&
               actionRef.action != null &&
               actionRef.action.WasPressedThisFrame();
    }

    private static bool IsPressed(InputActionReference actionRef)
    {
        return actionRef != null &&
               actionRef.action != null &&
               actionRef.action.IsPressed();
    }
}