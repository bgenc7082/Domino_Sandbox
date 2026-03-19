using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class DominoAutoSleep : MonoBehaviour
{
    [Header("Thresholds")]
    [SerializeField] private float linearSpeedThreshold = 0.05f;
    [SerializeField] private float angularSpeedThreshold = 0.05f;
    [SerializeField] private float requiredStillTime = 0.6f;

    [Header("Options")]
    [SerializeField] private bool freezePositionOnSleep = false;
    [SerializeField] private bool freezeRotationOnSleep = false;
    [SerializeField] private bool debugLogs = false;

    private Rigidbody rb;
    private float stillTimer;
    private bool monitoringActive;
    private bool isFrozen;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            Debug.LogError("[DominoAutoSleep] Rigidbody yok.");
            enabled = false;
            return;
        }
    }

    private void OnEnable()
    {
        stillTimer = 0f;
    }

    private void Update()
    {
        if (!monitoringActive || isFrozen || rb == null)
            return;

        if (rb.isKinematic)
            return;

        float linearSpeed = rb.linearVelocity.magnitude;
        float angularSpeed = rb.angularVelocity.magnitude;

        bool isStillEnough =
            linearSpeed <= linearSpeedThreshold &&
            angularSpeed <= angularSpeedThreshold;

        if (isStillEnough)
        {
            stillTimer += Time.deltaTime;

            if (stillTimer >= requiredStillTime)
                FreezeNow();
        }
        else
        {
            stillTimer = 0f;
        }
    }

    public void BeginMonitoring()
    {
        stillTimer = 0f;
        isFrozen = false;
        monitoringActive = true;

        if (debugLogs)
            Debug.Log($"[DominoAutoSleep:{name}] Monitoring baþladý.");
    }

    public void StopMonitoring()
    {
        stillTimer = 0f;
        monitoringActive = false;

        if (debugLogs)
            Debug.Log($"[DominoAutoSleep:{name}] Monitoring durdu.");
    }

    public void ResetFrozenState()
    {
        stillTimer = 0f;
        monitoringActive = false;
        isFrozen = false;

        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints.None;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        if (debugLogs)
            Debug.Log($"[DominoAutoSleep:{name}] Frozen state resetlendi.");
    }

    public void FreezeNow()
    {
        if (rb == null || isFrozen)
            return;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.Sleep();

        RigidbodyConstraints constraints = RigidbodyConstraints.None;

        if (freezePositionOnSleep)
        {
            constraints |= RigidbodyConstraints.FreezePositionX;
            constraints |= RigidbodyConstraints.FreezePositionY;
            constraints |= RigidbodyConstraints.FreezePositionZ;
        }

        if (freezeRotationOnSleep)
        {
            constraints |= RigidbodyConstraints.FreezeRotationX;
            constraints |= RigidbodyConstraints.FreezeRotationY;
            constraints |= RigidbodyConstraints.FreezeRotationZ;
        }

        rb.constraints = constraints;

        isFrozen = true;
        monitoringActive = false;

        if (debugLogs)
            Debug.Log($"[DominoAutoSleep:{name}] Freeze edildi.");
    }
}