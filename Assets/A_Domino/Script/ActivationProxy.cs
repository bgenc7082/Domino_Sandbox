using UnityEngine;

public class ActivationProxy : MonoBehaviour
{
    [SerializeField] private Rigidbody targetRigidbody;
    [SerializeField] private bool activateOnlyIfHitByDynamicBody = true;
    [SerializeField] private float minImpactVelocity = 0.005f;
    [SerializeField] private bool debugLogs = false;

    private bool activated;

    public void Setup(Rigidbody rb, bool debug)
    {
        targetRigidbody = rb;
        debugLogs = debug;
    }

    public void ForceActivate()
    {
        ActivateSelf();
    }

    private void OnCollisionEnter(Collision collision)
    {
        TryActivateFromCollision(collision);
    }

    private void OnCollisionStay(Collision collision)
    {
        TryActivateFromCollision(collision);
    }

    private void TryActivateFromCollision(Collision collision)
    {
        if (activated)
            return;

        if (targetRigidbody == null)
            return;

        Rigidbody otherRb = collision.rigidbody;

        if (activateOnlyIfHitByDynamicBody)
        {
            if (otherRb == null)
                return;

            if (otherRb.isKinematic)
                return;
        }

        if (collision.relativeVelocity.sqrMagnitude < (minImpactVelocity * minImpactVelocity))
            return;

        ActivateSelf();
    }

    private void ActivateSelf()
    {
        if (activated)
            return;

        if (targetRigidbody == null)
            return;

        activated = true;
        targetRigidbody.isKinematic = false;
        targetRigidbody.useGravity = true;
        targetRigidbody.interpolation = RigidbodyInterpolation.None;
        targetRigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
        targetRigidbody.detectCollisions = true;
        targetRigidbody.WakeUp();

        if (debugLogs)
            Debug.Log($"[DominoActivationProxy] Activated: {targetRigidbody.name}");
    }
}