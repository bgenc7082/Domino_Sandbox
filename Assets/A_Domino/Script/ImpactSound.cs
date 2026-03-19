using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
[RequireComponent(typeof(Rigidbody))]
public class ImpactSound : MonoBehaviour
{
    [Header("Audio")]
    [SerializeField] private AudioClip[] impactClips;
    [SerializeField] private float volumeMultiplier = 1f;

    [Header("Impact Rules")]
    [SerializeField] private float minImpactVelocity = 0.45f;
    [SerializeField] private float minImpulse = 0.05f;
    [SerializeField] private float soundCooldown = 0.06f;

    [Header("Randomize")]
    [SerializeField] private Vector2 randomPitchRange = new Vector2(0.95f, 1.05f);
    [SerializeField] private Vector2 randomVolumeRange = new Vector2(0.85f, 1f);

    [Header("Optional")]
    [SerializeField] private bool ignoreKinematicHits = true;
    [SerializeField] private bool debugLogs = false;

    private AudioSource _audioSource;
    private Rigidbody _rb;
    private float _lastSoundTime = -999f;

    private void Awake()
    {
        _audioSource = GetComponent<AudioSource>();
        _rb = GetComponent<Rigidbody>();

        _audioSource.playOnAwake = false;
        _audioSource.loop = false;
        _audioSource.spatialBlend = 1f;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (impactClips == null || impactClips.Length == 0)
            return;

        if (Time.time - _lastSoundTime < soundCooldown)
            return;

        if (ignoreKinematicHits && _rb.isKinematic)
            return;

        float relativeVelocity = collision.relativeVelocity.magnitude;
        float impulse = collision.impulse.magnitude;

        if (relativeVelocity < minImpactVelocity)
            return;

        if (impulse < minImpulse)
            return;

        PlayImpactSound(relativeVelocity);
    }

    private void PlayImpactSound(float impactStrength)
    {
        AudioClip clip = impactClips[Random.Range(0, impactClips.Length)];
        if (clip == null)
            return;

        float pitch = Random.Range(randomPitchRange.x, randomPitchRange.y);
        float randomVolume = Random.Range(randomVolumeRange.x, randomVolumeRange.y);

        float strengthFactor = Mathf.InverseLerp(minImpactVelocity, minImpactVelocity * 4f, impactStrength);
        float finalVolume = Mathf.Lerp(0.35f, 1f, strengthFactor) * randomVolume * volumeMultiplier;
        finalVolume = Mathf.Clamp01(finalVolume);

        _audioSource.pitch = pitch;
        _audioSource.PlayOneShot(clip, finalVolume);

        _lastSoundTime = Time.time;

        if (debugLogs)
        {
            Debug.Log(
                $"[ImpactSound] Sound played | impact: {impactStrength:F2} | volume: {finalVolume:F2} | pitch: {pitch:F2}",
                this
            );
        }
    }
}