using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Main menu KoMoGos! Home Together.
/// 1. Intro : pohon tumbuh, huruf judul jatuh satu per satu, "Home Together" dan tombol muncul,
///            komodo berjalan masuk dari kiri, tulisan petunjuk muncul.
/// 2. Idle  : komodo bernapas, pohon bergoyang, huruf judul bergelombang.
/// 3. Klik  : Start Game = komodo berjalan keluar ke kanan, lalu pindah ke level.
///            Settings   = komodo melompat bergantian, panel pengaturan dibuka/ditutup.
///            Quit       = komodo bergoyang, lalu game ditutup.
/// Setiap komodo cukup satu objek gambar (Image) dengan pivot (0.5, 0) di kaki.
/// </summary>
public class MainMenuKomoGos : MonoBehaviour
{
    [Header("Root")]
    [Tooltip("CanvasGroup di root menu, untuk memblokir klik selama animasi.")]
    [SerializeField] CanvasGroup menuGroup;

    [Header("Judul")]
    [Tooltip("Setiap huruf \"KoMoGos!\" sebagai objek TMP terpisah, urut kiri ke kanan. Pivot (0.5, 0).")]
    [SerializeField] RectTransform[] logoLetters;
    [Tooltip("Teks \"Home Together\". Pivot (0.5, 0.5).")]
    [SerializeField] RectTransform subtitle;

    [Header("Tombol")]
    [SerializeField] MenuSignButton startButton;
    [SerializeField] MenuSignButton settingsButton;
    [SerializeField] MenuSignButton quitButton;
    [SerializeField] GameObject settingsPanel;

    [Header("Komodo")]
    [Tooltip("Gambar komodo, urut dari belakang ke depan: Kork, Kurk, Kiki. Pivot (0.5, 0) di kaki.")]
    [SerializeField] RectTransform[] komodos;

    [Header("Dekorasi (opsional)")]
    [Tooltip("Pohon-pohon latar. Pivot (0.5, 0) supaya tumbuh dan bergoyang dari pangkal batang.")]
    [SerializeField] RectTransform[] trees;
    [Tooltip("Tulisan \"Bantu mereka pulang bersama!\" dengan komponen CanvasGroup.")]
    [SerializeField] CanvasGroup note;

    [Header("Transisi")]
    [Tooltip("Image full-screen warna krem untuk fade masuk dan keluar. Matikan Raycast Target-nya.")]
    [SerializeField] Image fadePanel;
    [SerializeField] string gameplaySceneName = "Level1";

    [Header("Pengaturan")]
    [SerializeField] bool playOnStart = true;
    [Tooltip("Seberapa tinggi huruf judul mulai jatuh (unit canvas).")]
    [SerializeField] float letterDropHeight = 340f;
    [Tooltip("Jarak komodo mulai berjalan dari kiri (unit canvas).")]
    [SerializeField] float walkInDistance = 600f;
    [Tooltip("Jarak komodo berjalan ke kanan saat Start Game ditekan (unit canvas).")]
    [SerializeField] float walkOutDistance = 1300f;
    [Tooltip("Tinggi lompatan kecil saat berjalan.")]
    [SerializeField] float hopHeight = 10f;

    [Header("Suara (opsional)")]
    [SerializeField] AudioSource sfxSource;
    [SerializeField] AudioClip popClip;
    [SerializeField] AudioClip clickClip;

    const float HopDuration = 0.3f;   // satu langkah: naik + turun
    const float WalkInDuration = 1.5f;
    const float WalkOutDuration = 1.9f;

    readonly List<Tween> idleTweens = new List<Tween>();
    MenuSignButton[] buttons;
    Sequence introSeq, outroSeq, waveSeq;
    Vector2[] komodoBase;
    float[] letterBaseY;
    float subtitleBaseY;
    bool leaving;

    static readonly float[] FallAngles = { 18f, -25f, 30f };

    // =====================================================================
    // Lifecycle
    // =====================================================================

    void Awake()
    {
        buttons = Array.FindAll(new[] { startButton, settingsButton, quitButton }, b => b != null);

        letterBaseY = new float[logoLetters.Length];
        for (int i = 0; i < logoLetters.Length; i++) letterBaseY[i] = logoLetters[i].anchoredPosition.y;
        if (subtitle != null) subtitleBaseY = subtitle.anchoredPosition.y;

        komodoBase = new Vector2[komodos.Length];
        for (int i = 0; i < komodos.Length; i++) komodoBase[i] = komodos[i].anchoredPosition;

        if (startButton != null) startButton.Clicked += OnStartClicked;
        if (settingsButton != null) settingsButton.Clicked += OnSettingsClicked;
        if (quitButton != null) quitButton.Clicked += OnQuitClicked;

        if (settingsPanel != null) settingsPanel.SetActive(false);
    }

    void Start()
    {
        if (playOnStart) PlayIntro();

        AudioManager.Instance.PlayBGM("menu");
    }

    void OnDestroy()
    {
        if (startButton != null) startButton.Clicked -= OnStartClicked;
        if (settingsButton != null) settingsButton.Clicked -= OnSettingsClicked;
        if (quitButton != null) quitButton.Clicked -= OnQuitClicked;
    }

    // =====================================================================
    // Intro
    // =====================================================================

    [ContextMenu("Play intro")]
    public void PlayIntro()
    {
        KillAll();
        SetInput(false);
        ResetPose();
        leaving = false;

        Sequence s = introSeq = DOTween.Sequence();

        // Layar terang perlahan
        if (fadePanel != null)
        {
            SetAlpha(fadePanel, 1f);
            s.Insert(0f, fadePanel.DOFade(0f, 0.5f));
        }

        // Pohon tumbuh dari tanah
        for (int i = 0; i < trees.Length; i++)
        {
            if (trees[i] == null) continue;
            trees[i].localScale = new Vector3(1f, 0f, 1f);
            s.Insert(0.1f + i * 0.1f, trees[i].DOScaleY(1f, 0.6f).SetEase(Ease.OutBack));
        }

        // Huruf judul jatuh satu per satu dan penyet saat mendarat
        for (int i = 0; i < logoLetters.Length; i++)
        {
            RectTransform l = logoLetters[i];
            float t = 0.25f + i * 0.075f;
            float land = t + 0.45f;

            SetY(l, letterBaseY[i] + letterDropHeight);
            s.Insert(t, l.DOAnchorPosY(letterBaseY[i], 0.45f).SetEase(Ease.InQuad));
            s.Insert(land, l.DOPunchScale(new Vector3(0.25f, -0.25f, 0f), 0.35f, 4, 0.5f));
            s.InsertCallback(land, () => PlaySfx(popClip, 0.5f));
        }

        // "Home Together" muncul
        if (subtitle != null)
        {
            subtitle.localScale = Vector3.zero;
            s.Insert(1.15f, subtitle.DOScale(1f, 0.5f).SetEase(Ease.OutBack));
        }

        // Tombol muncul satu per satu
        for (int i = 0; i < buttons.Length; i++)
        {
            float t = 1.5f + i * 0.14f;
            buttons[i].HideInstant();
            s.Insert(t, buttons[i].Appear());
            s.InsertCallback(t, () => PlaySfx(popClip));
        }

        // Komodo berjalan masuk dari kiri sambil melompat kecil, lalu penyet saat berhenti
        for (int i = 0; i < komodos.Length; i++)
        {
            RectTransform k = komodos[i];
            float t = 0.5f + i * 0.2f;

            SetX(k, komodoBase[i].x - walkInDistance);
            s.Insert(t, k.DOAnchorPosX(komodoBase[i].x, WalkInDuration).SetEase(Ease.OutQuad));
            s.Insert(t, Hop(i, Mathf.RoundToInt(WalkInDuration / HopDuration)));
            s.Insert(t + WalkInDuration, k.DOPunchScale(new Vector3(0.1f, -0.1f, 0f), 0.3f, 4, 0.5f));
        }

        // Tulisan petunjuk
        if (note != null)
        {
            note.alpha = 0f;
            s.Insert(2.6f, note.DOFade(1f, 0.5f));
        }

        s.OnComplete(OnIntroComplete).SetUpdate(true).SetLink(gameObject);
    }

    void OnIntroComplete()
    {
        foreach (MenuSignButton b in buttons) b.Unlock();
        SetInput(true);
        StartIdle();
    }

    // =====================================================================
    // Idle
    // =====================================================================

    void StartIdle()
    {
        StopIdle();

        // Komodo bernapas, tiap komodo beda tempo
        for (int i = 0; i < komodos.Length; i++)
        {
            AddIdle(komodos[i].DOScale(new Vector3(1.02f, 1.04f, 1f), 1f - i * 0.1f)
                              .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo));
        }

        // Huruf judul bergelombang
        for (int i = 0; i < logoLetters.Length; i++)
        {
            AddIdle(logoLetters[i].DOAnchorPosY(letterBaseY[i] + 6f, 0.8f)
                                  .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetDelay(i * 0.11f));
        }

        // Pohon bergoyang tertiup angin
        for (int i = 0; i < trees.Length; i++)
        {
            if (trees[i] == null) continue;
            trees[i].localEulerAngles = new Vector3(0f, 0f, -1.6f);
            AddIdle(trees[i].DOLocalRotate(new Vector3(0f, 0f, 1.6f), 1.3f + i * 0.25f)
                            .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo));
        }
    }

    void AddIdle(Tween t)
    {
        t.SetUpdate(true).SetLink(gameObject);
        idleTweens.Add(t);
    }

    void StopIdle()
    {
        foreach (Tween t in idleTweens) t?.Kill();
        idleTweens.Clear();

        for (int i = 0; i < komodos.Length; i++)
        {
            komodos[i].localScale = Vector3.one;
            komodos[i].localRotation = Quaternion.identity;
            SetY(komodos[i], komodoBase[i].y);
        }
        for (int i = 0; i < logoLetters.Length; i++) SetY(logoLetters[i], letterBaseY[i]);
        foreach (RectTransform t in trees) if (t != null) t.localRotation = Quaternion.identity;
    }

    // =====================================================================
    // Tombol
    // =====================================================================

    void OnStartClicked()
    {
        PlaySfx(clickClip);
        PlayOutro(() => SceneManager.LoadScene(gameplaySceneName));
    }

    void OnSettingsClicked()
    {
        PlaySfx(clickClip);
        WaveJump();
        if (settingsPanel != null) settingsPanel.SetActive(!settingsPanel.activeSelf);
    }

    void OnQuitClicked()
    {
        if (leaving) return;
        leaving = true;
        PlaySfx(clickClip);
        SetInput(false);
        StopIdle();

        // Komodo bergoyang: "jangan pergi dulu..."
        for (int i = 0; i < komodos.Length; i++)
        {
            komodos[i].DOPunchRotation(new Vector3(0f, 0f, 8f), 0.6f, 6, 0.5f)
                      .SetDelay(i * 0.06f).SetUpdate(true).SetLink(gameObject);
        }
        DOVirtual.DelayedCall(0.8f, QuitGame, true).SetLink(gameObject);
    }

    /// <summary>Semua komodo melompat bergantian seperti gelombang.</summary>
    void WaveJump()
    {
        waveSeq?.Kill(true);
        waveSeq = DOTween.Sequence();
        for (int i = 0; i < komodos.Length; i++)
        {
            SetY(komodos[i], komodoBase[i].y);
            waveSeq.Insert(i * 0.09f, komodos[i].DOAnchorPosY(komodoBase[i].y + 24f, 0.19f)
                                                .SetEase(Ease.OutQuad).SetLoops(2, LoopType.Yoyo));
        }
        waveSeq.SetUpdate(true).SetLink(gameObject);
    }

    // =====================================================================
    // Outro (Start Game)
    // =====================================================================

    [ContextMenu("Play outro")]
    public void PlayOutro() => PlayOutro(null);

    public void PlayOutro(Action onComplete)
    {
        if (leaving) return;
        leaving = true;

        KillAll();
        SetInput(false);

        Sequence s = outroSeq = DOTween.Sequence();

        // Tulisan petunjuk hilang, tombol terlepas dan jatuh
        if (note != null) s.Insert(0f, note.DOFade(0f, 0.25f));
        for (int i = 0; i < buttons.Length; i++)
            s.Insert(0.3f + i * 0.09f, buttons[i].Fall(FallAngles[i % FallAngles.Length]));

        // Judul terbang ke atas
        for (int i = 0; i < logoLetters.Length; i++)
            s.Insert(0.45f + i * 0.045f, logoLetters[i].DOAnchorPosY(letterBaseY[i] + letterDropHeight + 60f, 0.55f).SetEase(Ease.InBack));
        if (subtitle != null)
            s.Insert(0.6f, subtitle.DOAnchorPosY(subtitleBaseY + letterDropHeight + 60f, 0.5f).SetEase(Ease.InBack));

        // Komodo berjalan keluar ke kanan. Yang paling depan (terakhir di array) berangkat duluan
        // supaya mereka berjalan beriringan dan tidak saling menumpuk.
        for (int i = 0; i < komodos.Length; i++)
        {
            int k = komodos.Length - 1 - i;
            float t = 0.8f + i * 0.22f;
            s.Insert(t, komodos[k].DOAnchorPosX(komodoBase[k].x + walkOutDistance, WalkOutDuration).SetEase(Ease.InQuad));
            s.Insert(t, Hop(k, Mathf.RoundToInt(WalkOutDuration / HopDuration)));
        }

        // Layar memudar ke krem
        if (fadePanel != null) s.Insert(2.9f, fadePanel.DOFade(1f, 0.5f));

        s.OnComplete(() => onComplete?.Invoke()).SetUpdate(true).SetLink(gameObject);
    }

    // =====================================================================
    // Helper
    // =====================================================================

    /// <summary>Lompatan kecil berulang untuk animasi berjalan.</summary>
    Tween Hop(int index, int steps)
    {
        RectTransform k = komodos[index];
        float baseY = komodoBase[index].y;
        SetY(k, baseY);
        return k.DOAnchorPosY(baseY + hopHeight, HopDuration * 0.5f)
                .SetEase(Ease.OutQuad)
                .SetLoops(Mathf.Max(1, steps) * 2, LoopType.Yoyo);
    }

    void KillAll()
    {
        introSeq?.Kill();
        outroSeq?.Kill();
        waveSeq?.Kill(true);
        StopIdle();
    }

    void ResetPose()
    {
        for (int i = 0; i < komodos.Length; i++)
        {
            komodos[i].anchoredPosition = komodoBase[i];
            komodos[i].localScale = Vector3.one;
            komodos[i].localRotation = Quaternion.identity;
        }
        foreach (RectTransform t in trees) if (t != null) t.localScale = Vector3.one;
        if (subtitle != null)
        {
            SetY(subtitle, subtitleBaseY);
            subtitle.localScale = Vector3.one;
        }
        if (settingsPanel != null) settingsPanel.SetActive(false);
    }

    void SetInput(bool on)
    {
        if (menuGroup != null) menuGroup.blocksRaycasts = on;
    }

    void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void PlaySfx(AudioClip clip, float volume = 1f)
    {
        if (sfxSource == null || clip == null) return;
        sfxSource.pitch = UnityEngine.Random.Range(0.94f, 1.08f);
        sfxSource.PlayOneShot(clip, volume);
    }

    static void SetAlpha(Image img, float a)
    {
        Color c = img.color;
        c.a = a;
        img.color = c;
    }

    static void SetX(RectTransform rt, float x)
    {
        Vector2 p = rt.anchoredPosition;
        p.x = x;
        rt.anchoredPosition = p;
    }

    static void SetY(RectTransform rt, float y)
    {
        Vector2 p = rt.anchoredPosition;
        p.y = y;
        rt.anchoredPosition = p;
    }
}