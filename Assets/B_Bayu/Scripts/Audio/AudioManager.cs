using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// AudioManager — satu script untuk semua suara (BGM + SFX).
///
/// SETUP
///   1. Buat GameObject kosong "AudioManager", tambahkan script ini, isi daftar BGM & SFX.
///   2. Jadikan prefab, lalu taruh prefab itu di SETIAP scene.
///   3. Di tiap scene, isi "Scene Bgm" dengan ID BGM-nya (mis. "menu" / "gameplay").
///   Hanya AudioManager pertama yang memutar suara dan tetap hidup antar scene.
///   Salinan di scene berikutnya otomatis meneruskan perintahnya ke AudioManager itu.
///
/// DARI KODE
///   AudioManager.Instance.PlaySFX("jump");
///   AudioManager.Instance.PlayBGM("gameplay");
///   AudioManager.Instance.StopBGM();
///
/// DARI INSPECTOR (tanpa kode)
///   Button > On Click () > drag AudioManager di scene > AudioManager.PlaySFX (string) > isi "ui_click".
/// </summary>
[DefaultExecutionOrder(-1000)] // Awake duluan, supaya Instance sudah siap dipakai script lain
[DisallowMultipleComponent]
public class AudioManager : MonoBehaviour
{
    [Serializable]
    public class Sound
    {
        [Tooltip("Nama untuk memanggil suara ini, mis. \"jump\". Huruf besar/kecil tidak berpengaruh.")]
        public string id;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
    }

    // ───────────────────────── Inspector ─────────────────────────

    [Header("Daftar Suara (edit di prefab)")]
    [SerializeField] List<Sound> bgmList = new List<Sound>();
    [SerializeField] List<Sound> sfxList = new List<Sound>();

    [Header("Scene Ini")]
    [Tooltip("ID BGM yang diputar saat scene ini dimulai. Kosongkan = BGM tidak diubah.")]
    [SerializeField] string sceneBgm = "";

    [Tooltip("Slider volume di scene ini (opsional, mis. di menu Settings / Pause).")]
    [SerializeField] Slider bgmSlider;
    [SerializeField] Slider sfxSlider;

    [Header("Pengaturan")]
    [Tooltip("Durasi crossfade antar BGM (detik).")]
    [SerializeField, Min(0f)] float fadeDuration = 1f;

    [Tooltip("Variasi pitch acak untuk SFX supaya tidak monoton. 0 = mati.")]
    [SerializeField, Range(0f, 0.3f)] float sfxPitchVariation = 0.05f;

    [Tooltip("Jumlah SFX yang bisa bunyi bersamaan.")]
    [SerializeField, Min(1)] int maxSfxAtOnce = 10;

    // ───────────────────────── Singleton ─────────────────────────

    const float SfxCooldown = 0.05f; // SFX yang sama tidak bisa menumpuk dalam 0.05 detik
    const string KeyBgm = "volume_bgm";
    const string KeySfx = "volume_sfx";

    static AudioManager instance;
    static bool isQuitting;

    public static AudioManager Instance
    {
        get
        {
            if (instance == null && !isQuitting)
            {
                Debug.LogWarning("[AudioManager] Tidak ada AudioManager di scene ini. Taruh prefab AudioManager " +
                                 "di scene ini. Untuk sementara dibuat AudioManager kosong (tanpa suara).");
                new GameObject("AudioManager (kosong)").AddComponent<AudioManager>().autoCreated = true;
            }
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
        isQuitting = false;
    }

    // ───────────────────────── State ─────────────────────────

    readonly Dictionary<string, Sound> bgmLookup = new Dictionary<string, Sound>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Sound> sfxLookup = new Dictionary<string, Sound>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, float> lastSfxTime = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
    readonly List<AudioSource> sfxSources = new List<AudioSource>();

    // Dua AudioSource BGM dipakai bergantian supaya bisa crossfade.
    readonly AudioSource[] bgmSources = new AudioSource[2];
    readonly float[] bgmClipVolume = new float[2];
    readonly float[] bgmFade = new float[2];
    int activeBgm;
    int nextSfx;
    Coroutine fadeRoutine;

    bool autoCreated;
    bool settingsDirty;
    float settingsChangedTime;

    public float BgmVolume { get; private set; }
    public float SfxVolume { get; private set; }

    /// <summary>ID BGM yang sedang diputar (null jika tidak ada).</summary>
    public string CurrentBgm { get; private set; }

    // ───────────────────────── Lifecycle ─────────────────────────

    void Awake()
    {
        if (instance != null && instance != this)
        {
            // Sudah ada AudioManager dari scene sebelumnya → yang ini jadi perantara saja.
            if (!instance.autoCreated) return;

            // Ganti AudioManager kosong sementara dengan yang ini.
            Destroy(instance.gameObject);
        }

        instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        foreach (Sound s in bgmList) AddToLookup(bgmLookup, s, "BGM");
        foreach (Sound s in sfxList) AddToLookup(sfxLookup, s, "SFX");

        for (int i = 0; i < bgmSources.Length; i++)
        {
            bgmSources[i] = CreateSource("BGM " + i);
            bgmSources[i].loop = true;
            bgmSources[i].priority = 0; // prioritas tertinggi, supaya musik tidak terpotong
        }
        for (int i = 0; i < maxSfxAtOnce; i++)
            sfxSources.Add(CreateSource("SFX " + i));

        BgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyBgm, 1f));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfx, 1f));
    }

    void Start()
    {
        // Berlaku untuk AudioManager utama maupun salinan di scene lain.
        if (!string.IsNullOrWhiteSpace(sceneBgm)) PlayBGM(sceneBgm);
        HookSlider(bgmSlider, true);
        HookSlider(sfxSlider, false);
    }

    void Update()
    {
        // Simpan volume sebentar setelah slider berhenti digeser.
        if (settingsDirty && Time.unscaledTime - settingsChangedTime > 0.5f) SaveSettings();
    }

    void OnApplicationQuit()
    {
        isQuitting = true;
        SaveSettings();
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            SaveSettings();
            instance = null;
        }
    }

    // ───────────────────────── SFX ─────────────────────────

    /// <summary>Putar SFX berdasarkan ID dari daftar SFX.</summary>
    public void PlaySFX(string id)
    {
        if (instance != this) { if (instance != null) instance.PlaySFX(id); return; }
        if (string.IsNullOrEmpty(id)) return;

        Sound s;
        if (!sfxLookup.TryGetValue(id, out s))
        {
            Debug.LogWarning("[AudioManager] SFX '" + id + "' tidak ada di daftar SFX.", this);
            return;
        }

        float last;
        if (lastSfxTime.TryGetValue(id, out last) && Time.unscaledTime - last < SfxCooldown) return;
        lastSfxTime[id] = Time.unscaledTime;

        float pitch = 1f + UnityEngine.Random.Range(-sfxPitchVariation, sfxPitchVariation);
        PlayClip(s.clip, s.volume, pitch);
    }

    /// <summary>Putar AudioClip langsung sebagai SFX (tanpa perlu didaftarkan).</summary>
    public void PlaySFX(AudioClip clip)
    {
        if (instance != this) { if (instance != null) instance.PlaySFX(clip); return; }
        PlayClip(clip, 1f, 1f);
    }

    void PlayClip(AudioClip clip, float volume, float pitch)
    {
        if (clip == null) return;

        // Cari AudioSource yang sedang kosong; kalau semua sibuk, pakai ulang secara bergiliran.
        int index = nextSfx;
        for (int i = 0; i < sfxSources.Count; i++)
        {
            int k = (nextSfx + i) % sfxSources.Count;
            if (!sfxSources[k].isPlaying) { index = k; break; }
        }
        nextSfx = (index + 1) % sfxSources.Count;

        AudioSource src = sfxSources[index];
        src.clip = clip;
        src.volume = volume * SfxVolume;
        src.pitch = pitch;
        src.Play();
    }

    // ───────────────────────── BGM ─────────────────────────

    /// <summary>Ganti BGM dengan crossfade.</summary>
    public void PlayBGM(string id)
    {
        PlayBGM(id, fadeDuration);
    }

    /// <summary>Ganti BGM dengan durasi crossfade tertentu (detik).</summary>
    public void PlayBGM(string id, float fade)
    {
        if (instance != this) { if (instance != null) instance.PlayBGM(id, fade); return; }

        Sound s;
        if (string.IsNullOrEmpty(id) || !bgmLookup.TryGetValue(id, out s) || s.clip == null)
        {
            Debug.LogWarning("[AudioManager] BGM '" + id + "' tidak ada di daftar BGM (atau clip-nya kosong).", this);
            return;
        }

        CurrentBgm = id;

        AudioSource current = bgmSources[activeBgm];
        if (current.clip == s.clip && current.isPlaying)
        {
            // BGM yang sama sudah diputar (mis. restart level): lanjutkan, jangan ulang dari awal.
            bgmClipVolume[activeBgm] = s.volume;
            StartFade(Crossfade(activeBgm, fade));
            return;
        }

        activeBgm = 1 - activeBgm;
        AudioSource next = bgmSources[activeBgm];
        next.clip = s.clip;
        bgmClipVolume[activeBgm] = s.volume;
        bgmFade[activeBgm] = 0f;
        ApplyBgmVolume();
        next.Play();
        StartFade(Crossfade(activeBgm, fade));
    }

    /// <summary>Hentikan BGM dengan fade out.</summary>
    public void StopBGM()
    {
        StopBGM(fadeDuration);
    }

    public void StopBGM(float fade)
    {
        if (instance != this) { if (instance != null) instance.StopBGM(fade); return; }
        CurrentBgm = null;
        StartFade(Crossfade(-1, fade)); // -1 = semua BGM di-fade out
    }

    void StartFade(IEnumerator routine)
    {
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(routine);
    }

    // Pakai unscaledDeltaTime supaya fade tetap jalan saat Time.timeScale = 0 (pause).
    IEnumerator Crossfade(int target, float duration)
    {
        float start0 = bgmFade[0];
        float start1 = bgmFade[1];
        float end0 = target == 0 ? 1f : 0f;
        float end1 = target == 1 ? 1f : 0f;

        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = t / duration;
            bgmFade[0] = Mathf.Lerp(start0, end0, k);
            bgmFade[1] = Mathf.Lerp(start1, end1, k);
            ApplyBgmVolume();
            yield return null;
        }

        bgmFade[0] = end0;
        bgmFade[1] = end1;
        ApplyBgmVolume();

        for (int i = 0; i < bgmSources.Length; i++)
        {
            if (i == target) continue;
            bgmSources[i].Stop();
            bgmSources[i].clip = null;
        }
    }

    void ApplyBgmVolume()
    {
        for (int i = 0; i < bgmSources.Length; i++)
            bgmSources[i].volume = bgmClipVolume[i] * bgmFade[i] * BgmVolume;
    }

    // ───────────────────────── Volume ─────────────────────────

    /// <summary>Atur volume BGM 0..1 (tersimpan otomatis). Bisa dipasang ke Slider.OnValueChanged.</summary>
    public void SetBgmVolume(float value)
    {
        if (instance != this) { if (instance != null) instance.SetBgmVolume(value); return; }
        BgmVolume = Mathf.Clamp01(value);
        ApplyBgmVolume();
        MarkSettingsDirty();
    }

    /// <summary>Atur volume SFX 0..1 (tersimpan otomatis). Bisa dipasang ke Slider.OnValueChanged.</summary>
    public void SetSfxVolume(float value)
    {
        if (instance != this) { if (instance != null) instance.SetSfxVolume(value); return; }
        SfxVolume = Mathf.Clamp01(value);
        MarkSettingsDirty();
    }

    void HookSlider(Slider slider, bool isBgm)
    {
        if (slider == null || instance == null) return;

        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.SetValueWithoutNotify(isBgm ? instance.BgmVolume : instance.SfxVolume);

        if (isBgm) slider.onValueChanged.AddListener(SetBgmVolume);
        else slider.onValueChanged.AddListener(SetSfxVolume);
    }

    void MarkSettingsDirty()
    {
        settingsDirty = true;
        settingsChangedTime = Time.unscaledTime;
    }

    void SaveSettings()
    {
        if (!settingsDirty) return;
        PlayerPrefs.SetFloat(KeyBgm, BgmVolume);
        PlayerPrefs.SetFloat(KeySfx, SfxVolume);
        PlayerPrefs.Save();
        settingsDirty = false;
    }

    // ───────────────────────── Helper ─────────────────────────

    void AddToLookup(Dictionary<string, Sound> lookup, Sound s, string label)
    {
        if (s == null || string.IsNullOrWhiteSpace(s.id)) return;

        string key = s.id.Trim();
        if (lookup.ContainsKey(key))
            Debug.LogWarning("[AudioManager] ID " + label + " ganda: '" + key + "'. Yang dipakai entri pertama.", this);
        else
            lookup.Add(key, s);
    }

    AudioSource CreateSource(string objectName)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(transform, false);

        AudioSource src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        return src;
    }
}