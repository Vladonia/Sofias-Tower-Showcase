using UnityEngine;

public class GryundexDrone : MonoBehaviour
{
    [Header("Настройки полета курьера")]
    [SerializeField] private float speed = 10f;
    [SerializeField] private float damage = 40f;
    [Header("Настройки ПВО (Живучесть)")]
    [SerializeField] private int minHitsToDestroy = 5;
    [SerializeField] private int maxHitsToDestroy = 10;

    private int targetHitsToDestroy = 5;
    private int currentHits = 0;
    [Header("Визуальные эффекты (Без URP 2D Light!)")]
    [SerializeField] private GameObject explosionParticlesPrefab;

    private Vector3 moveDirection;
    public int FlightDirection => horizontalDirection;
    public bool IsDestroyed => isExploded;
    private Floor targetFloor;
    private bool isExploded = false;
    private int horizontalDirection = 1;
    private SpriteRenderer droneSpriteRenderer;
    private Collider2D droneCollider;
    private AudioSource flightAudioSource;
    private float flightFadeMultiplier = 0f;
    private bool isFadingOutFlight = false;

    public bool IsThreatActive
    {
        get
        {
            if (isExploded) return false;
            if (horizontalDirection == 1 && transform.position.x > 5.5f) return false;
            if (horizontalDirection == -1 && transform.position.x < -5.5f) return false;
            return true;
        }
    }

    private void Awake()
    {
        droneSpriteRenderer = GetComponent<SpriteRenderer>();
        droneCollider = GetComponent<Collider2D>();
    }

    public void Launch(Floor floorTarget, Vector3 spawnPosition, int sideDirection)
    {
        transform.position = spawnPosition;
        targetFloor = floorTarget;
        horizontalDirection = sideDirection;
        isExploded = false;
        currentHits = 0;
        targetHitsToDestroy = Random.Range(minHitsToDestroy, maxHitsToDestroy + 1);
        gameObject.SetActive(true);

        float randomAngle = Random.Range(-13f, 6f);
        float RadAngle = randomAngle * Mathf.Deg2Rad;

        moveDirection = new Vector3(Mathf.Cos(RadAngle) * horizontalDirection, Mathf.Sin(RadAngle), 0f).normalized;

        float spriteAngle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, spriteAngle);

        transform.localScale = new Vector3(0.2f, 0.2f * horizontalDirection, 0.2f);
        StartFlightAudio();
    }

    private void Update()
    {
        UpdateFlightAudio();
        if (isExploded) return;
        transform.position += moveDirection * speed * Time.deltaTime;
        bool passedTargetLeftToRight = (horizontalDirection == 1 && transform.position.x > 5.5f);
        bool passedTargetRightToLeft = (horizontalDirection == -1 && transform.position.x < -5.5f);

        if ((passedTargetLeftToRight || passedTargetRightToLeft) && !isExploded)
        {
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.StopDroneTracking();
            }
            if (UIAlarmManager.Instance != null)
            {
                UIAlarmManager.Instance.VerifyActiveAirThreats();
            }
        }
        if (transform.position.y <= -3.5f)
        {
            isExploded = true;
            StartCoroutine(GroundExplosionRoutine());
            return;
        }
        if (Mathf.Abs(transform.position.x) > 25f || transform.position.y > 15f)
        {
            Destroy(gameObject);
        }
    }
    private System.Collections.IEnumerator GroundExplosionRoutine()
    {
        isFadingOutFlight = true;
        if (SoundManager.Instance != null) SoundManager.Instance.PlayDroneExplosion();

        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.TriggerShake(0.25f, 0.12f);
        }

        ParticleSystem explosionParticles = GetComponentInChildren<ParticleSystem>();
        if (explosionParticles != null)
        {
            explosionParticles.Play();
        }

        if (droneCollider != null) Destroy(droneCollider);
        moveDirection = Vector3.zero;

        yield return new WaitForSeconds(0.04f);
        if (droneSpriteRenderer != null) droneSpriteRenderer.enabled = false;

        yield return new WaitForSeconds(4.0f);

        if (UIAlarmManager.Instance != null) UIAlarmManager.Instance.VerifyActiveAirThreats();
        Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (isExploded) return;

        Floor floor = collision.GetComponent<Floor>();
        if (floor != null && floor.IsPlaced)
        {
            isExploded = true;
            StartCoroutine(ExplosionAndPenetrationRoutine(floor));
        }
    }

    private System.Collections.IEnumerator ExplosionAndPenetrationRoutine(Floor floor)
    {
        isFadingOutFlight = true;
        if (SoundManager.Instance != null) SoundManager.Instance.PlayDroneExplosion();

        floor.TakeDamage(damage);
        if (Random.Range(0f, 100f) <= 50f)
        {
            floor.Ignite();
        }
        else
        {
            floor.TriggerShortCircuitBlackout();
        }

        Rigidbody2D floorRb = floor.GetComponent<Rigidbody2D>();
        if (floorRb != null)
        {
            Vector2 pushForce = new Vector2(horizontalDirection * 3.5f, 0.5f);
            floorRb.AddForceAtPosition(pushForce, transform.position, ForceMode2D.Impulse);
        }

        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.TriggerShake(0.3f, 0.18f);
        }

        ParticleSystem explosionParticles = GetComponentInChildren<ParticleSystem>();
        if (explosionParticles != null)
        {
            explosionParticles.Play();
        }

        if (droneCollider != null) Destroy(droneCollider);

        yield return new WaitForSeconds(0.04f);

        if (droneSpriteRenderer != null) droneSpriteRenderer.enabled = false;

        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.StopDroneTracking();
        }

        yield return new WaitForSeconds(1.0f);
        if (UIAlarmManager.Instance != null) UIAlarmManager.Instance.VerifyActiveAirThreats();
        yield return new WaitForSeconds(3.0f);
        Destroy(gameObject);
    }
    public void TakeBulletHit()
    {
        if (isExploded) return;

        currentHits++;
        if (currentHits >= targetHitsToDestroy)
        {
            if (MetaProgressionManager.Instance != null) MetaProgressionManager.Instance.RegisterDroneShotDown();
            if (SoundManager.Instance != null) SoundManager.Instance.PlayDroneExplosion();
            isExploded = true;
            StartCoroutine(AirInterceptExplosionRoutine());
        }
    }

    private System.Collections.IEnumerator AirInterceptExplosionRoutine()
    {
        isFadingOutFlight = true;
        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.TriggerShake(0.2f, 0.12f);
            CameraFollow.Instance.StopDroneTracking();
        }

        ParticleSystem explosionParticles = GetComponentInChildren<ParticleSystem>();
        if (explosionParticles != null)
        {
            explosionParticles.Play();
        }

        if (droneCollider != null) Destroy(droneCollider);
        moveDirection = Vector3.zero;

        yield return new WaitForSeconds(0.04f);
        if (droneSpriteRenderer != null) droneSpriteRenderer.enabled = false;

        yield return new WaitForSeconds(1.0f);
        if (UIAlarmManager.Instance != null) UIAlarmManager.Instance.DeactivateAirAlarm();
        yield return new WaitForSeconds(3.0f);
        Destroy(gameObject);
    }
    private void StartFlightAudio()
    {
        if (SoundManager.Instance == null || SoundManager.Instance.droneFlightSound == null) return;
        AudioClip clip = SoundManager.Instance.droneFlightSound.clip;
        if (clip == null) return;

        if (flightAudioSource == null)
        {
            flightAudioSource = gameObject.AddComponent<AudioSource>();
        }

        flightAudioSource.clip = clip;
        flightAudioSource.loop = false;
        flightAudioSource.playOnAwake = false;
        flightAudioSource.volume = 0f;
        flightFadeMultiplier = 0f;
        isFadingOutFlight = false;
        flightAudioSource.Play();
    }

    private void UpdateFlightAudio()
    {
        if (flightAudioSource == null || !flightAudioSource.isPlaying) return;
        if (SoundManager.Instance == null || SoundManager.Instance.droneFlightSound == null) return;
        float fadeSpeed = 1f / 0.5f;
        if (isFadingOutFlight)
        {
            flightFadeMultiplier = Mathf.MoveTowards(flightFadeMultiplier, 0f, fadeSpeed * Time.deltaTime);
            if (flightFadeMultiplier <= 0.001f)
            {
                flightAudioSource.Stop();
                return;
            }
        }
        else
        {
            flightFadeMultiplier = Mathf.MoveTowards(flightFadeMultiplier, 1f, fadeSpeed * Time.deltaTime);
        }
        float proximityFactor = 1f;
        float pan = 0f;
        if (Camera.main != null)
        {
            Vector2 camPos = Camera.main.transform.position;
            Vector2 dronePos = transform.position;
            float dist = Vector2.Distance(camPos, dronePos);
            proximityFactor = Mathf.Lerp(1.0f, 0.15f, Mathf.InverseLerp(3f, 22f, dist));
            pan = Mathf.Clamp((dronePos.x - camPos.x) / 15f, -0.85f, 0.85f);
        }

        float baseVol = SoundManager.Instance.WorldVolume * SoundManager.Instance.droneFlightSound.volumeScale;
        flightAudioSource.volume = baseVol * flightFadeMultiplier * proximityFactor;
        flightAudioSource.panStereo = pan;
    }
    private void OnDestroy()
    {
        if (!gameObject.scene.isLoaded) return;
        if (UIAlarmManager.Instance != null)
        {
            UIAlarmManager.Instance.VerifyActiveAirThreats();
        }
    }
}
