using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[System.Serializable]
public class SoundEntry
{
    public AudioClip clip;
    [Range(0f, 2f)]
    public float volumeScale = 1.0f;
}

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("1. Плейлисты Музыки (День 6 / Ночь 6 / Престиж 1)")]
    [SerializeField] private SoundEntry mainMenuMusicTrack;
    [SerializeField] private SoundEntry[] dayPlaylist;       
    [SerializeField] private SoundEntry[] nightPlaylist;     
    [SerializeField] private SoundEntry prestigeMusicTrack;  

    [Header("2. Канал Интерфейса (UI и Экономика)")]
    [SerializeField] private SoundEntry uiClick;           
    [SerializeField] private SoundEntry farmClick;         
    [SerializeField] private SoundEntry coinSound;         
    [SerializeField] private SoundEntry purchaseSound;     
    [SerializeField] private SoundEntry questComplete;

    [Header("3. Канал Мира — Строительство и Ремонт")]
    [SerializeField] private SoundEntry floorDrop;         
    [SerializeField] private SoundEntry weldFloors;        
    [SerializeField] private SoundEntry alignTower;        
    [SerializeField] private SoundEntry[] repairFloorCycle;
    [SerializeField] private SoundEntry extinguishFire;    
    [SerializeField] private SoundEntry[] gasValveCycle;   

    [Header("4. Канал Мира — Катастрофы и Взрывы")]
    [SerializeField] private SoundEntry[] floorExplosions; 
    [SerializeField] private SoundEntry gasExplosion;      
    [SerializeField] private SoundEntry droneExplosion;    
    [SerializeField] private SoundEntry lightningStrike;   
    [SerializeField] private SoundEntry earthquake;       
    [Header("5. Сигнализации (Loop / Кроссфейд)")]
    [SerializeField] private SoundEntry airAlarm;          
    [SerializeField] private SoundEntry gasAlarmLoop;      
    [SerializeField] private SoundEntry fireAlarmLoop;     

    [Header("6. Локальные звуки объектов")]
    public SoundEntry floorBurningLoop;                    
    public SoundEntry antiAirShot;                         
    public SoundEntry droneFlightSound;                    

    private AudioSource musicSource;
    private AudioSource uiSource;

    private List<AudioSource> worldOneShotPool = new List<AudioSource>();
    private const int WORLD_POOL_SIZE = 24;

    private AudioSource gasAlarmSource;
    private AudioSource fireAlarmSource;
    private AudioSource[] airAlarmCrossfadeSources = new AudioSource[2];
    private int activeAirAlarmTrackIndex = 0;
    private Coroutine airAlarmCoroutine;
    private bool isAirAlarmRunning = false;

    private int gasValveCycleIndex = 0;
    private int repairCycleIndex = 0;
    private Dictionary<AudioClip, float> lastPlayTimes = new Dictionary<AudioClip, float>();

    private int dayTrackIdx = 0;
    private int nightTrackIdx = 0;
    private bool hasStartedDayPlaylist = false;
    private bool hasStartedNightPlaylist = false;
    private bool lastKnownIsDay = true;
    private bool waitingForNextTimeOfDay = false;
    private SoundEntry currentPlayingMusicEntry;
    private Coroutine musicTransitionCoroutine;
    private bool isMusicTransitioning = false;
    private float musicFadeMultiplier = 0f;

    private float currentDuckMultiplier = 1.0f;
    private float explosionDuckTimer = 0f;
    private float worldFadeOutMultiplier = 1.0f;
    private Coroutine worldFadeRoutine;
    private const string MUSIC_VOL_KEY = "Audio_MusicStep";
    private const string UI_VOL_KEY = "Audio_UIStep";
    private const string WORLD_VOL_KEY = "Audio_WorldStep";

    public float MusicVolume { get; private set; } = 1.0f;
    public float UIVolume { get; private set; } = 1.0f;
    public float WorldVolume { get; private set; } = 1.0f;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SetupAllAudioChannels();
            LoadVolumes();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        StartMusicForCurrentScene(false);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        waitingForNextTimeOfDay = false;
        explosionDuckTimer = 0f;
        ForceStopAllWorldAudio();
        StartMusicForCurrentScene(true);
    }

    private void Update()
    {
        UpdateMusicDucking();
        UpdateActiveLoopsVolume();
        UpdateDayNightMusicSystem();
    }

    private void SetupAllAudioChannels()
    {
        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = false;

        uiSource = gameObject.AddComponent<AudioSource>();
        uiSource.playOnAwake = false;

        for (int i = 0; i < WORLD_POOL_SIZE; i++)
        {
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            worldOneShotPool.Add(src);
        }

        gasAlarmSource = CreateLoopChannel(gasAlarmLoop);
        fireAlarmSource = CreateLoopChannel(fireAlarmLoop);

        for (int i = 0; i < 2; i++)
        {
            airAlarmCrossfadeSources[i] = gameObject.AddComponent<AudioSource>();
            airAlarmCrossfadeSources[i].playOnAwake = false;
            airAlarmCrossfadeSources[i].loop = false;
        }
    }

    private AudioSource CreateLoopChannel(SoundEntry entry)
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;
        if (entry != null && entry.clip != null) src.clip = entry.clip;
        return src;
    }

    private void LoadVolumes()
    {
        float musicStep = Mathf.Clamp(PlayerPrefs.GetFloat(MUSIC_VOL_KEY, 5f), 0f, 10f);
        float uiStep = Mathf.Clamp(PlayerPrefs.GetFloat(UI_VOL_KEY, 5f), 0f, 10f);
        float worldStep = Mathf.Clamp(PlayerPrefs.GetFloat(WORLD_VOL_KEY, 5f), 0f, 10f);

        MusicVolume = musicStep / 10f;
        UIVolume = uiStep / 5f;
        WorldVolume = worldStep / 5f;

        UpdateActiveLoopsVolume();
    }

    public void SetMusicVolume(float sliderStep)
    {
        float clampedStep = Mathf.Clamp(Mathf.Round(sliderStep), 0f, 10f);
        MusicVolume = clampedStep / 10f;
        PlayerPrefs.SetFloat(MUSIC_VOL_KEY, clampedStep);
        PlayerPrefs.Save();
        UpdateActiveLoopsVolume();
    }

    public void SetUIVolume(float sliderStep)
    {
        float clampedStep = Mathf.Clamp(Mathf.Round(sliderStep), 0f, 10f);
        UIVolume = clampedStep / 5f;
        PlayerPrefs.SetFloat(UI_VOL_KEY, clampedStep);
        PlayerPrefs.Save();
    }

    public void SetWorldVolume(float sliderStep)
    {
        float clampedStep = Mathf.Clamp(Mathf.Round(sliderStep), 0f, 10f);
        WorldVolume = clampedStep / 5f;
        PlayerPrefs.SetFloat(WORLD_VOL_KEY, clampedStep);
        PlayerPrefs.Save();
        UpdateActiveLoopsVolume();
    }
    private void UpdateMusicDucking()
    {
        if (explosionDuckTimer > 0f)
        {
            explosionDuckTimer -= Time.deltaTime;
        }

        bool hasLoudDisaster =
            isAirAlarmRunning ||
            (gasAlarmSource != null && gasAlarmSource.isPlaying) ||
            (fireAlarmSource != null && fireAlarmSource.isPlaying) ||
            DisasterManager.IsEarthquakeActive ||
            (explosionDuckTimer > 0f);

        float targetDuck = hasLoudDisaster ? 0.25f : 1.0f;
        float speed = hasLoudDisaster ? (1f / 0.35f) : (1f / 0.8f);
        currentDuckMultiplier = Mathf.MoveTowards(currentDuckMultiplier, targetDuck, speed * Time.deltaTime);
    }

    private void UpdateActiveLoopsVolume()
    {
        if (musicSource != null && currentPlayingMusicEntry != null)
        {
            musicSource.volume = MusicVolume * currentPlayingMusicEntry.volumeScale * musicFadeMultiplier * currentDuckMultiplier;
        }

        if (gasAlarmSource != null && gasAlarmSource.isPlaying && gasAlarmLoop != null)
            gasAlarmSource.volume = WorldVolume * gasAlarmLoop.volumeScale * worldFadeOutMultiplier;

        if (fireAlarmSource != null && fireAlarmSource.isPlaying && fireAlarmLoop != null)
            fireAlarmSource.volume = WorldVolume * fireAlarmLoop.volumeScale * worldFadeOutMultiplier;
    }

    private void StartMusicForCurrentScene(bool fadeOutPrevious)
    {
        string activeScene = SceneManager.GetActiveScene().name;

        if (activeScene == "MainMenu")
        {
            if (mainMenuMusicTrack != null && mainMenuMusicTrack.clip != null)
            {
                SwitchMusicToEntry(mainMenuMusicTrack, loopTrack: true, fadeOutFirst: fadeOutPrevious);
            }
            return;
        }

        if (activeScene == "Prestige")
        {
            if (prestigeMusicTrack != null && prestigeMusicTrack.clip != null)
            {
                SwitchMusicToEntry(prestigeMusicTrack, loopTrack: true, fadeOutFirst: fadeOutPrevious);
            }
            return;
        }

        bool isDay = DisasterManager.Instance != null ? DisasterManager.Instance.IsDaytime : true;
        lastKnownIsDay = isDay;
        waitingForNextTimeOfDay = false;

        SoundEntry nextEntry = GetNextEntryForTimeOfDay(isDay);
        if (nextEntry != null && nextEntry.clip != null)
        {
            SwitchMusicToEntry(nextEntry, loopTrack: false, fadeOutFirst: fadeOutPrevious);
        }
    }

    private void UpdateDayNightMusicSystem()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        if (activeScene == "Prestige" || activeScene == "MainMenu") return;
        if (musicSource == null || !Application.isFocused) return;

        bool currentIsDay = DisasterManager.Instance != null ? DisasterManager.Instance.IsDaytime : true;
        float secondsLeftInPhase = DisasterManager.Instance != null ? DisasterManager.Instance.SecondsUntilDayNightSwitch : 999f;

        if (currentIsDay != lastKnownIsDay)
        {
            lastKnownIsDay = currentIsDay;
            waitingForNextTimeOfDay = false;

            SoundEntry newPhaseEntry = GetNextEntryForTimeOfDay(currentIsDay);
            if (newPhaseEntry != null && newPhaseEntry.clip != null)
            {
                SwitchMusicToEntry(newPhaseEntry, loopTrack: false, fadeOutFirst: musicSource.isPlaying);
            }
            return;
        }

        if (musicSource.isPlaying && !isMusicTransitioning && musicSource.clip != null)
        {
            float remainingClipTime = musicSource.clip.length - musicSource.time;

            if (remainingClipTime <= 1.0f)
            {
                musicFadeMultiplier = Mathf.Clamp01(remainingClipTime / 1.0f);
            }
            else if (secondsLeftInPhase <= 1.0f)
            {
                musicFadeMultiplier = Mathf.Clamp01(secondsLeftInPhase / 1.0f);
            }
        }

        if (!musicSource.isPlaying && !isMusicTransitioning && !waitingForNextTimeOfDay)
        {
            if (secondsLeftInPhase < 30.0f)
            {
                waitingForNextTimeOfDay = true;
                return;
            }

            SoundEntry nextTrack = GetNextEntryForTimeOfDay(currentIsDay);
            if (nextTrack != null && nextTrack.clip != null)
            {
                SwitchMusicToEntry(nextTrack, loopTrack: false, fadeOutFirst: false);
            }
        }
    }

    private SoundEntry GetNextEntryForTimeOfDay(bool isDay)
    {
        if (isDay)
        {
            if (dayPlaylist == null || dayPlaylist.Length == 0) return null;
            if (!hasStartedDayPlaylist)
            {
                hasStartedDayPlaylist = true;
                dayTrackIdx = 0;
            }
            else
            {
                dayTrackIdx = (dayTrackIdx + 1) % dayPlaylist.Length;
            }
            return dayPlaylist[dayTrackIdx];
        }
        else
        {
            if (nightPlaylist == null || nightPlaylist.Length == 0) return null;
            if (!hasStartedNightPlaylist)
            {
                hasStartedNightPlaylist = true;
                nightTrackIdx = 0;
            }
            else
            {
                nightTrackIdx = (nightTrackIdx + 1) % nightPlaylist.Length;
            }
            return nightPlaylist[nightTrackIdx];
        }
    }

    private void SwitchMusicToEntry(SoundEntry nextEntry, bool loopTrack, bool fadeOutFirst)
    {
        if (musicTransitionCoroutine != null) StopCoroutine(musicTransitionCoroutine);
        musicTransitionCoroutine = StartCoroutine(MusicFadeTransitionRoutine(nextEntry, loopTrack, fadeOutFirst));
    }

    private IEnumerator MusicFadeTransitionRoutine(SoundEntry nextEntry, bool loopTrack, bool fadeOutFirst)
    {
        isMusicTransitioning = true;

        if (fadeOutFirst && musicSource.isPlaying && musicFadeMultiplier > 0.01f)
        {
            while (musicFadeMultiplier > 0.001f)
            {
                musicFadeMultiplier = Mathf.MoveTowards(musicFadeMultiplier, 0f, Time.unscaledDeltaTime / 1.0f);
                yield return null;
            }
        }

        musicSource.Stop();
        musicFadeMultiplier = 0f;

        currentPlayingMusicEntry = nextEntry;
        musicSource.clip = nextEntry.clip;
        musicSource.loop = loopTrack;
        musicSource.time = 0f;
        musicSource.Play();

        while (musicFadeMultiplier < 0.999f)
        {
            musicFadeMultiplier = Mathf.MoveTowards(musicFadeMultiplier, 1f, Time.unscaledDeltaTime / 1.0f);
            yield return null;
        }

        musicFadeMultiplier = 1f;
        isMusicTransitioning = false;
        musicTransitionCoroutine = null;
    }
    private AudioSource GetAvailableWorldChannel()
    {
        for (int i = 0; i < worldOneShotPool.Count; i++)
        {
            if (!worldOneShotPool[i].isPlaying)
                return worldOneShotPool[i];
        }
        return worldOneShotPool[0];
    }

    private bool CanPlayClipNow(AudioClip clip, float minInterval)
    {
        float now = Time.unscaledTime;
        if (lastPlayTimes.TryGetValue(clip, out float lastTime))
        {
            if (now - lastTime < minInterval) return false;
        }
        lastPlayTimes[clip] = now;
        return true;
    }

    public float Calculate2DProximity(Vector3 worldPos, float fullVolumeRadius = 4f, float maxHearingRadius = 22f)
    {
        if (Camera.main == null) return 1f;
        float dist = Vector2.Distance(Camera.main.transform.position, worldPos);
        return Mathf.Lerp(1.0f, 0.05f, Mathf.InverseLerp(fullVolumeRadius, maxHearingRadius, dist));
    }

    private void PlayUIEntry(SoundEntry entry, float minInterval = 0.04f, bool randomPitch = true)
    {
        if (entry == null || entry.clip == null || uiSource == null || UIVolume <= 0.001f) return;
        if (!CanPlayClipNow(entry.clip, minInterval)) return;

        uiSource.pitch = randomPitch ? Random.Range(0.94f, 1.06f) : 1f;
        uiSource.PlayOneShot(entry.clip, UIVolume * entry.volumeScale);
    }

    private void PlayWorldEntry(SoundEntry entry, float minInterval = 0.03f, bool randomPitch = true, float customVolumeMult = 1.0f)
    {
        if (entry == null || entry.clip == null || WorldVolume <= 0.001f) return;
        if (!CanPlayClipNow(entry.clip, minInterval)) return;

        AudioSource src = GetAvailableWorldChannel();
        src.clip = entry.clip;
        src.loop = false;
        src.pitch = randomPitch ? Random.Range(0.94f, 1.06f) : 1f;
        src.volume = WorldVolume * entry.volumeScale * customVolumeMult;
        src.Play();
    }

    public void PlayUIClick() => PlayUIEntry(uiClick, 0.03f, true);
    public void PlayFarmClick() => PlayUIEntry(farmClick, 0.04f, true);
    public void PlayCoin() => PlayUIEntry(coinSound, 0.05f, true);
    public void PlayPurchase() => PlayUIEntry(purchaseSound, 0.04f, true);
    public void PlayQuestComplete() => PlayUIEntry(questComplete, 0.2f, false);

    public void PlayFloorDrop() => PlayWorldEntry(floorDrop, 0.06f, true);
    public void PlayWeld() => PlayWorldEntry(weldFloors, 0.1f, false);
    public void PlayAlignTower() => PlayWorldEntry(alignTower, 0.1f, false);

    public void PlayRepairHit(bool isManual, Vector3 worldPos)
    {
        if (repairFloorCycle == null || repairFloorCycle.Length == 0) return;

        SoundEntry currentEntry = repairFloorCycle[repairCycleIndex];
        repairCycleIndex = (repairCycleIndex + 1) % repairFloorCycle.Length;

        float mult = isManual ? 1.0f : (0.5f * Calculate2DProximity(worldPos, 4f, 20f));
        PlayWorldEntry(currentEntry, 0.04f, false, mult);
    }

    public void PlayExtinguish(bool isManual, Vector3 worldPos)
    {
        float mult = isManual ? 1.0f : (0.5f * Calculate2DProximity(worldPos, 4f, 20f));
        PlayWorldEntry(extinguishFire, 0.04f, true, mult);
    }

    public void PlayGasValveStep()
    {
        if (gasValveCycle == null || gasValveCycle.Length == 0) return;

        SoundEntry currentEntry = gasValveCycle[gasValveCycleIndex];
        gasValveCycleIndex = (gasValveCycleIndex + 1) % gasValveCycle.Length;

        PlayWorldEntry(currentEntry, 0.03f, false);
    }

    public void PlayFloorExplosion()
    {
        if (floorExplosions == null || floorExplosions.Length == 0) return;
        int rnd = Random.Range(0, floorExplosions.Length);
        explosionDuckTimer = Mathf.Max(explosionDuckTimer, 2.5f);
        PlayWorldEntry(floorExplosions[rnd], 0.02f, true);
    }

    public void PlayGasExplosion()
    {
        explosionDuckTimer = Mathf.Max(explosionDuckTimer, 2.5f);
        PlayWorldEntry(gasExplosion, 0.02f, true);
    }

    public void PlayDroneExplosion()
    {
        explosionDuckTimer = Mathf.Max(explosionDuckTimer, 2.5f);
        PlayWorldEntry(droneExplosion, 0.02f, true);
    }

    public void PlayLightning()
    {
        explosionDuckTimer = Mathf.Max(explosionDuckTimer, 2.0f);
        PlayWorldEntry(lightningStrike, 0.15f, true);
    }

    public void PlayEarthquake(float totalDuration = 5.0f)
    {
        if (earthquake == null || earthquake.clip == null) return;
        StartCoroutine(EarthquakeAudioRoutine(totalDuration));
    }

    private IEnumerator EarthquakeAudioRoutine(float duration)
    {
        AudioSource src = GetAvailableWorldChannel();
        src.clip = earthquake.clip;
        src.loop = true;
        src.pitch = 1f;
        src.volume = 0f;
        src.Play();

        float fadeInTime = 1.0f;
        float fadeOutTime = 1.0f;
        float sustainTime = Mathf.Max(0f, duration - fadeInTime - fadeOutTime);

        float t = 0f;
        while (t < fadeInTime)
        {
            t += Time.deltaTime;
            float ratio = Mathf.Clamp01(t / fadeInTime);
            src.volume = ratio * WorldVolume * earthquake.volumeScale;
            yield return null;
        }

        float s = 0f;
        while (s < sustainTime)
        {
            s += Time.deltaTime;
            src.volume = WorldVolume * earthquake.volumeScale;
            yield return null;
        }

        float f = 0f;
        while (f < fadeOutTime)
        {
            f += Time.deltaTime;
            float ratio = 1f - Mathf.Clamp01(f / fadeOutTime);
            src.volume = ratio * WorldVolume * earthquake.volumeScale;
            yield return null;
        }

        src.Stop();
        src.loop = false;
    }

    public void SetAirAlarmAudioState(bool active)
    {
        if (active)
        {
            if (isAirAlarmRunning) return;

            isAirAlarmRunning = true;
            if (airAlarmCoroutine != null) StopCoroutine(airAlarmCoroutine);

            if (airAlarmCrossfadeSources[activeAirAlarmTrackIndex].isPlaying)
            {
                activeAirAlarmTrackIndex = (activeAirAlarmTrackIndex + 1) % 2;
            }

            airAlarmCoroutine = StartCoroutine(AirAlarmCrossfadeRoutine());
        }
        else
        {
            isAirAlarmRunning = false;
        }
    }

    private IEnumerator AirAlarmCrossfadeRoutine()
    {
        if (airAlarm == null || airAlarm.clip == null) yield break;

        float clipLength = airAlarm.clip.length;
        float overlapLeadTime = 1.0f;

        while (isAirAlarmRunning)
        {
            AudioSource currentSrc = airAlarmCrossfadeSources[activeAirAlarmTrackIndex];
            currentSrc.clip = airAlarm.clip;
            currentSrc.volume = WorldVolume * airAlarm.volumeScale;
            currentSrc.Play();

            float waitTime = Mathf.Max(0.1f, clipLength - overlapLeadTime);
            float elapsed = 0f;
            while (elapsed < waitTime)
            {
                elapsed += Time.deltaTime;
                currentSrc.volume = WorldVolume * airAlarm.volumeScale;
                yield return null;
            }

            if (!isAirAlarmRunning)
            {
                break;
            }

            activeAirAlarmTrackIndex = (activeAirAlarmTrackIndex + 1) % 2;
        }

        while (airAlarmCrossfadeSources[0].isPlaying || airAlarmCrossfadeSources[1].isPlaying)
        {
            for (int i = 0; i < 2; i++)
            {
                if (airAlarmCrossfadeSources[i].isPlaying)
                    airAlarmCrossfadeSources[i].volume = WorldVolume * airAlarm.volumeScale;
            }
            yield return null;
        }

        airAlarmCoroutine = null;
    }

    public void SetGasAlarmLoop(bool active) => ToggleLoopChannel(gasAlarmSource, gasAlarmLoop, active);
    public void SetFireAlarmLoop(bool active) => ToggleLoopChannel(fireAlarmSource, fireAlarmLoop, active);

    private void ToggleLoopChannel(AudioSource src, SoundEntry entry, bool active)
    {
        if (src == null || entry == null || entry.clip == null) return;

        if (active)
        {
            if (src.clip != entry.clip) src.clip = entry.clip;
            src.volume = WorldVolume * entry.volumeScale;
            if (!src.isPlaying) src.Play();
        }
        else
        {
            if (src.isPlaying) src.Stop();
        }
    }
    public void FadeOutAndStopAllWorldLoops(float duration = 1.0f)
    {
        if (worldFadeRoutine != null) StopCoroutine(worldFadeRoutine);
        worldFadeRoutine = StartCoroutine(FadeOutWorldAudioRoutine(duration));
    }

    private IEnumerator FadeOutWorldAudioRoutine(float duration)
    {
        isAirAlarmRunning = false;
        float t = 0f;

        while (t != 1f)
        {
            t = Mathf.MoveTowards(t, 1f, Time.unscaledDeltaTime / Mathf.Max(0.1f, duration));
            worldFadeOutMultiplier = 1f - t;

            for (int i = 0; i != airAlarmCrossfadeSources.Length; i++)
            {
                if (airAlarmCrossfadeSources[i] != null && airAlarmCrossfadeSources[i].isPlaying && airAlarm != null)
                {
                    airAlarmCrossfadeSources[i].volume = WorldVolume * airAlarm.volumeScale * worldFadeOutMultiplier;
                }
            }

            for (int i = 0; i != worldOneShotPool.Count; i++)
            {
                if (worldOneShotPool[i] != null && worldOneShotPool[i].isPlaying)
                {
                    worldOneShotPool[i].volume *= worldFadeOutMultiplier;
                }
            }

            yield return null;
        }

        ForceStopAllWorldAudio();
        worldFadeRoutine = null;
    }

    public void ForceStopAllWorldAudio()
    {
        isAirAlarmRunning = false;
        explosionDuckTimer = 0f;
        worldFadeOutMultiplier = 1.0f;

        if (airAlarmCoroutine != null)
        {
            StopCoroutine(airAlarmCoroutine);
            airAlarmCoroutine = null;
        }

        for (int i = 0; i != airAlarmCrossfadeSources.Length; i++)
        {
            if (airAlarmCrossfadeSources[i] != null) airAlarmCrossfadeSources[i].Stop();
        }

        if (gasAlarmSource != null) gasAlarmSource.Stop();
        if (fireAlarmSource != null) fireAlarmSource.Stop();

        for (int i = 0; i != worldOneShotPool.Count; i++)
        {
            if (worldOneShotPool[i] != null)
            {
                worldOneShotPool[i].Stop();
                worldOneShotPool[i].loop = false;
            }
        }
    }
}
