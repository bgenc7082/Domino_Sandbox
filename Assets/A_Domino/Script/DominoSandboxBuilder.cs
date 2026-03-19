using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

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
    [SerializeField] private InputActionReference toggleStartPanelAction; // Enter
    [SerializeField] private InputActionReference holdRightMouseAction;
    [SerializeField] private InputActionReference holdMiddleMouseAction;
    [SerializeField] private InputActionReference toggleEraseModeAction; // Backspace
    [SerializeField] private InputActionReference resetSnapshotAction;   // R

    [Header("Placement")]
    [SerializeField] private LayerMask placementMask = ~0;
    [SerializeField] private float maxRayDistance = 500f;
    [SerializeField] private float surfaceOffset = 0.01f;

    [Header("Placement Orientation")]
    [SerializeField] private bool placeSidewaysOnX = false;
    [SerializeField] private float sidewaysXAngle = 90f;

    [Header("Rotation")]
    [SerializeField] private float rotationStep = 15f;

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
    [SerializeField] private float autoSnapshotInterval = 0.75f;
    [SerializeField] private bool saveSnapshotOnEveryBuildChange = true;
    [SerializeField] private float clearDestroyDelay = 0.01f;

    [Header("Color")]
    [SerializeField] private Color currentPlaceableColor = Color.white;
    [SerializeField] private string baseColorProperty = "_BaseColor";
    [SerializeField] private string colorPropertyFallback = "_Color";

    [Header("Random Domino Generate")]
    [SerializeField] private int randomGenerateCount = 100;
    [SerializeField] private Transform randomGenerateStartPoint;
    [SerializeField] private float randomStepMin = 0.22f;
    [SerializeField] private float randomStepMax = 0.32f;
    [SerializeField] private float randomTurnChance = 0.18f;
    [SerializeField] private float randomTurnAngle = 90f;
    [SerializeField] private bool allowSidewaysPlacementInGenerator = true;
    [SerializeField] private float sidewaysChance = 0.25f;
    [SerializeField] private bool randomizeColorsInGenerator = true;
    [SerializeField]
    private List<Color> generatorColorPalette = new List<Color>()
    {
        Color.white,
        Color.red,
        Color.blue,
        Color.green,
        Color.yellow
    };
    [SerializeField] private float generatorSurfaceYOffset = 0f;
    [SerializeField] private bool clearBeforeGenerate = false;
    [SerializeField] private float generatorBlockRadius = 0.08f;

    [Header("Debug")]
    [SerializeField] private bool debugLogs = false;
    [SerializeField] private bool drawRay = false;

    private GameObject previewInstance;
    private Renderer[] previewRenderers;
    private Collider[] previewColliders;
    private Rigidbody[] previewRigidbodies;
    private Material previewRuntimeMaterial;

    private float currentYaw;
    private bool canPlace;
    private Vector3 previewPosition;
    private Quaternion previewRotation;

    private bool isEraseMode;
    private bool isPushMode;
    private bool chainPhysicsActivated;
    private bool isClearing;

    private bool snapshotDirty;
    private float nextAutoSnapshotTime;

    private readonly List<PlacedObjectData> placedObjects = new List<PlacedObjectData>();
    private readonly List<PlacedObjectSnapshot> savedSnapshot = new List<PlacedObjectSnapshot>();

    public int SelectedPlaceableIndex => selectedPlaceableIndex;
    public bool EraseModeActive => isEraseMode;
    public int PlacedObjectCount => placedObjects.Count;
    public bool PushModeActive => isPushMode;
    public bool HasSavedSnapshot => savedSnapshot.Count > 0;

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
        RefreshPushModeVisuals();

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

        HandlePushModeToggle();
        HandleEraseModeToggle();

        if (isPushMode)
        {
            HandlePushMode();
            return;
        }

        if (isEraseMode)
        {
            HandleEraseMode();
            return;
        }

        HandleRotation();
        UpdatePreview();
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

    private Vector3 GetGeneratorStartPosition()
    {
        if (randomGenerateStartPoint != null)
            return randomGenerateStartPoint.position;

        return transform.position;
    }

    private Color GetRandomGeneratorColor()
    {
        if (!randomizeColorsInGenerator || generatorColorPalette == null || generatorColorPalette.Count == 0)
            return currentPlaceableColor;

        return generatorColorPalette[Random.Range(0, generatorColorPalette.Count)];
    }

    private int GetDominoDefinitionIndexForGenerator()
    {
        if (placeables == null || placeables.Count == 0)
            return -1;

        List<int> validIndices = new List<int>();

        for (int i = 0; i < placeables.Count; i++)
        {
            if (placeables[i] != null &&
                placeables[i].prefab != null &&
                placeables[i].includeInDominoChain)
            {
                validIndices.Add(i);
            }
        }

        if (validIndices.Count == 0)
            return -1;

        return validIndices[Random.Range(0, validIndices.Count)];
    }

    private GameObject SpawnGeneratedDomino(int definitionIndex, Vector3 position, Quaternion rotation, Color color)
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

        if (def.supportsColorOverride && def.baseMaterial != null)
        {
            Renderer[] renderers = spawned.GetComponentsInChildren<Renderer>(true);
            Material runtimeMat = new Material(def.baseMaterial);
            SetMaterialColor(runtimeMat, color);
            ApplyMaterialToRenderers(renderers, runtimeMat);
        }

        placedObjects.Add(new PlacedObjectData
        {
            root = spawned,
            definitionIndex = definitionIndex,
            placedColor = color
        });

        return spawned;
    }

    public void GenerateRandomDominoPath()
    {
        if (isClearing)
            return;

        if (randomGenerateCount <= 0)
        {
            Debug.LogWarning("[DominoSandboxBuilder] randomGenerateCount 0 veya daha küçük.");
            return;
        }

        if (clearBeforeGenerate)
            ClearSceneAndForgetImmediately();

        int safetyLimit = Mathf.Max(randomGenerateCount * 5, 100);
        int generated = 0;
        int attempts = 0;

        Vector3 currentPos = GetGeneratorStartPosition();
        Vector3 currentDir = Vector3.forward;

        while (generated < randomGenerateCount && attempts < safetyLimit)
        {
            attempts++;

            int definitionIndex = GetDominoDefinitionIndexForGenerator();
            if (definitionIndex < 0)
            {
                Debug.LogError("[DominoSandboxBuilder] Generator için uygun domino definition bulunamadı.");
                return;
            }

            PlaceableDefinition def = placeables[definitionIndex];
            if (def == null || def.prefab == null)
                continue;

            float step = Random.Range(randomStepMin, randomStepMax);

            if (generated > 0 && Random.value < randomTurnChance)
            {
                float signedTurn = Random.value < 0.5f ? -randomTurnAngle : randomTurnAngle;
                currentDir = Quaternion.Euler(0f, signedTurn, 0f) * currentDir;
                currentDir.Normalize();
            }

            bool sideways = allowSidewaysPlacementInGenerator && Random.value < sidewaysChance;

            float yaw = Mathf.Atan2(currentDir.x, currentDir.z) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.Euler(sideways ? sidewaysXAngle : 0f, yaw, 0f);

            Vector3 spawnPos = currentPos;
            spawnPos.y += generatorSurfaceYOffset;

            if (generated > 0)
                spawnPos += currentDir * step;

            if (IsGeneratorPositionBlocked(spawnPos, generatorBlockRadius))
                continue;

            Color spawnColor = GetRandomGeneratorColor();

            GameObject spawned = SpawnGeneratedDomino(definitionIndex, spawnPos, rot, spawnColor);
            if (spawned == null)
                continue;

            currentPos = spawnPos;
            generated++;
        }

        chainPhysicsActivated = false;
        MarkSnapshotDirty();
        SaveSnapshotNow();

        if (debugLogs)
            Debug.Log($"[DominoSandboxBuilder] Random domino generate tamamlandı. Generated={generated}/{randomGenerateCount}");
    }

    private bool IsGeneratorPositionBlocked(Vector3 position, float radius)
    {
        for (int i = 0; i < placedObjects.Count; i++)
        {
            if (placedObjects[i] == null || placedObjects[i].root == null)
                continue;

            Vector3 otherPos = placedObjects[i].root.transform.position;
            otherPos.y = position.y;

            if (Vector3.Distance(position, otherPos) < radius)
                return true;
        }

        return false;
    }

    public void ClearSceneAndForgetImmediately()
    {
        if (isClearing)
            return;

        savedSnapshot.Clear();
        snapshotDirty = false;
        chainPhysicsActivated = false;

        if (pushPointIndicator != null)
            pushPointIndicator.SetActive(false);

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

        if (!placeSidewaysOnX)
            return yawRotation;

        return yawRotation * Quaternion.Euler(sidewaysXAngle, 0f, 0f);
    }

    public void ToggleSidewaysPlacement()
    {
        placeSidewaysOnX = !placeSidewaysOnX;

        if (debugLogs)
            Debug.Log("[DominoSandboxBuilder] Sideways placement: " + placeSidewaysOnX);
    }

    public void SetSidewaysPlacement(bool enabled)
    {
        placeSidewaysOnX = enabled;

        if (debugLogs)
            Debug.Log("[DominoSandboxBuilder] Sideways placement set to: " + placeSidewaysOnX);
    }

    private void HandlePushModeToggle()
    {
        if (!WasPressedThisFrame(toggleStartPanelAction))
            return;

        isPushMode = !isPushMode;

        if (isPushMode)
            isEraseMode = false;

        SetPreviewVisible(false);
        RefreshPushModeVisuals();

        if (debugLogs)
            Debug.Log($"[DominoSandboxBuilder] Push mode: {isPushMode}");
    }

    private void RefreshPushModeVisuals()
    {
        if (pushModeText != null)
            pushModeText.SetActive(isPushMode);

        if (pushPointIndicator != null)
            pushPointIndicator.SetActive(false);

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

    private void HandleEraseModeToggle()
    {
        if (!WasPressedThisFrame(toggleEraseModeAction))
            return;

        isEraseMode = !isEraseMode;

        if (isEraseMode)
            isPushMode = false;

        SetPreviewVisible(false);
        RefreshPushModeVisuals();

        if (debugLogs)
            Debug.Log($"[DominoSandboxBuilder] Erase mode: {isEraseMode}");
    }

    private void HandlePushMode()
    {
        canPlace = false;
        SetPreviewVisible(false);

        if (buildCamera == null || pointAction == null || pointAction.action == null)
        {
            if (pushPointIndicator != null)
                pushPointIndicator.SetActive(false);
            return;
        }

        if (IsCommonInputBlocked())
        {
            if (pushPointIndicator != null)
                pushPointIndicator.SetActive(false);
            return;
        }

        Vector2 screenPos = pointAction.action.ReadValue<Vector2>();
        Ray ray = buildCamera.ScreenPointToRay(screenPos);

        if (drawRay)
            Debug.DrawRay(ray.origin, ray.direction * maxRayDistance, Color.yellow);

        if (!Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, pushMask, QueryTriggerInteraction.Ignore))
        {
            if (pushPointIndicator != null)
                pushPointIndicator.SetActive(false);
            return;
        }

        GameObject placedRoot = FindPlacedRoot(hit.collider.transform);
        if (placedRoot == null)
        {
            if (pushPointIndicator != null)
                pushPointIndicator.SetActive(false);
            return;
        }

        Rigidbody targetRb = placedRoot.GetComponent<Rigidbody>();
        if (targetRb == null)
            targetRb = placedRoot.GetComponentInChildren<Rigidbody>();

        if (targetRb == null)
        {
            if (pushPointIndicator != null)
                pushPointIndicator.SetActive(false);
            return;
        }

        UpdatePushIndicator(hit);

        if (WasPressedThisFrame(placeAction))
            PushPlacedObject(placedRoot, targetRb, hit);
    }

    private void UpdatePushIndicator(RaycastHit hit)
    {
        if (pushPointIndicator == null)
            return;

        pushPointIndicator.SetActive(true);
        pushPointIndicator.transform.position = hit.point + hit.normal * pushPointOffset;

        Vector3 lookDir = hit.normal.sqrMagnitude > 0.0001f ? hit.normal : Vector3.up;
        pushPointIndicator.transform.rotation = Quaternion.LookRotation(lookDir, Vector3.up);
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

        if (pushPointIndicator != null)
            pushPointIndicator.SetActive(false);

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
            return;

        if (WasPressedThisFrame(rotateLeftAction))
            currentYaw -= rotationStep;

        if (WasPressedThisFrame(rotateRightAction))
            currentYaw += rotationStep;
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

        Vector2 screenPos = pointAction.action.ReadValue<Vector2>();
        Ray ray = buildCamera.ScreenPointToRay(screenPos);

        if (drawRay)
            Debug.DrawRay(ray.origin, ray.direction * maxRayDistance, Color.green);

        if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, placementMask, QueryTriggerInteraction.Ignore))
        {
            canPlace = true;

            Bounds bounds = CalculateBounds(previewRenderers);
            float halfHeight = bounds.extents.y;

            previewPosition = hit.point + hit.normal * (halfHeight + surfaceOffset);
            previewRotation = GetPlacementRotation();

            previewInstance.transform.SetPositionAndRotation(previewPosition, previewRotation);
            SetPreviewVisible(true);
        }
        else
        {
            canPlace = false;
            SetPreviewVisible(false);
        }
    }

    private void HandlePlacement()
    {
        if (!WasPressedThisFrame(placeAction))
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

        if (selected.supportsColorOverride && selected.baseMaterial != null)
        {
            Renderer[] renderers = spawned.GetComponentsInChildren<Renderer>(true);
            Material runtimeMat = new Material(selected.baseMaterial);
            SetMaterialColor(runtimeMat, placedColor);
            ApplyMaterialToRenderers(renderers, runtimeMat);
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

        Destroy(root);
        chainPhysicsActivated = false;
        MarkSnapshotDirty();

        if (saveSnapshotOnEveryBuildChange)
            SaveSnapshotNow();

        if (debugLogs)
            Debug.Log("[DominoSandboxBuilder] Obje silindi.");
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
        chainPhysicsActivated = false;

        for (int i = 0; i < savedSnapshot.Count; i++)
            SpawnFromSnapshot(savedSnapshot[i], i);

        snapshotDirty = false;
        nextAutoSnapshotTime = Time.time + autoSnapshotInterval;

        if (pushPointIndicator != null)
            pushPointIndicator.SetActive(false);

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

        if (pushPointIndicator != null)
            pushPointIndicator.SetActive(false);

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

        if (def.supportsColorOverride && def.baseMaterial != null)
        {
            Renderer[] renderers = spawned.GetComponentsInChildren<Renderer>(true);
            Material runtimeMat = new Material(def.baseMaterial);
            SetMaterialColor(runtimeMat, snapshot.color);
            ApplyMaterialToRenderers(renderers, runtimeMat);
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
            Material[] mats = new Material[rend.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++)
                mats[i] = mat;

            rend.materials = mats;
        }
    }

    private bool IsBuildInputBlocked()
    {
        if (isEraseMode || isPushMode || isClearing)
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

    private Bounds CalculateBounds(Renderer[] rends)
    {
        if (rends == null || rends.Length == 0)
            return new Bounds(previewInstance != null ? previewInstance.transform.position : Vector3.zero, Vector3.one);

        Bounds bounds = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++)
            bounds.Encapsulate(rends[i].bounds);

        return bounds;
    }

    private void SetPreviewVisible(bool visible)
    {
        if (previewRenderers == null)
            return;

        foreach (Renderer rend in previewRenderers)
            rend.enabled = visible;
    }

    private static void EnableAction(InputActionReference actionRef)
    {
        actionRef?.action?.Enable();
    }

    private static void DisableAction(InputActionReference actionRef)
    {
        actionRef?.action?.Disable();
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