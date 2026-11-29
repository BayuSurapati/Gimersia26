using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Satu potret karakter di HUD (mis. Bajo, Rinca, Ora).
/// Diatur oleh CharacterSwitchUI. Animasi diterapkan ke child "Visual",
/// supaya area klik tidak ikut mengecil dan tidak bentrok dengan LayoutGroup.
/// </summary>
[RequireComponent(typeof(Button))]
public class CharacterPortrait : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Referensi")]
    [Tooltip("Child berisi bingkai + wajah. Pivot (0.5, 0.5).")]
    [SerializeField] RectTransform visual;
    [Tooltip("CanvasGroup di Visual, untuk meredupkan potret yang tidak aktif.")]
    [SerializeField] CanvasGroup visualGroup;
    [Tooltip("Teks nama, mis. \"Bajo (1)\". Opsional.")]
    [SerializeField] RectTransform label;

    /// <summary>Dipanggil saat potret diklik.</summary>
    public event Action<CharacterPortrait> Clicked;

    public RectTransform Visual => visual;
    public bool IsActive { get; private set; }
    /// <summary>Jika false, efek hover dimatikan (mis. saat level gagal/selesai).</summary>
    public bool InputEnabled { get; set; } = true;

    // Nilai diisi oleh CharacterSwitchUI lewat Configure()
    float activeScale = 1.15f;
    float inactiveScale = 0.9f;
    float inactiveAlpha = 0.7f;
    float hoverScale = 0.97f;

    Button button;
    Sequence seq;
    Vector2 labelBasePos;
    bool hovered;

    float TargetScale => IsActive ? activeScale : (hovered && InputEnabled ? hoverScale : inactiveScale);
    float TargetAlpha => IsActive ? 1f : inactiveAlpha;

    void Awake()
    {
        button = GetComponent<Button>();
        if (visual == null) visual = (RectTransform)transform;
        if (label != null) labelBasePos = label.anchoredPosition;
        button.onClick.AddListener(() => Clicked?.Invoke(this));
    }

    public void Configure(float active, float inactive, float alpha, float hover)
    {
        activeScale = active;
        inactiveScale = inactive;
        inactiveAlpha = alpha;
        hoverScale = hover;
    }

    // =====================================================================
    // Aktif / tidak aktif
    // =====================================================================

    public void SetActive(bool active, bool animate)
    {
        bool changed = active != IsActive;
        IsActive = active;

        if (!animate)
        {
            KillAndReset();
            visual.localScale = Vector3.one * TargetScale;
            SetAlpha(TargetAlpha);
            return;
        }
        if (!changed) return;

        KillAndReset();
        seq = DOTween.Sequence();

        if (active)
        {
            // Pop kenyal: melebar → meninggi → menetap, lalu menggeleng kecil
            float a = activeScale;
            seq.Append(visual.DOScale(new Vector3(a * 1.13f, a * 0.85f, 1f), 0.12f).SetEase(Ease.OutQuad))
               .Append(visual.DOScale(new Vector3(a * 0.92f, a * 1.06f, 1f), 0.10f).SetEase(Ease.InOutQuad))
               .Append(visual.DOScale(a, 0.20f).SetEase(Ease.OutBack))
               .Insert(0.15f, visual.DOPunchRotation(new Vector3(0f, 0f, 10f), 0.45f, 6, 0.5f));

            if (visualGroup != null) seq.Insert(0f, visualGroup.DOFade(1f, 0.15f));
            if (label != null) seq.Insert(0.1f, label.DOPunchAnchorPos(new Vector2(0f, 8f), 0.3f, 4, 0.5f));
        }
        else
        {
            seq.Append(visual.DOScale(TargetScale, 0.2f).SetEase(Ease.OutQuad));
            if (visualGroup != null) seq.Join(visualGroup.DOFade(inactiveAlpha, 0.2f));
        }

        seq.SetUpdate(true).SetLink(gameObject);
    }

    /// <summary>Respons kecil saat pemain memilih karakter yang sudah aktif.</summary>
    public void Punch()
    {
        KillAndReset();
        visual.localScale = Vector3.one * activeScale;
        seq = DOTween.Sequence()
            .Append(visual.DOPunchScale(new Vector3(0.15f, -0.12f, 0f), 0.3f, 5, 0.6f))
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    // =====================================================================
    // Hover (hanya untuk potret yang tidak aktif)
    // =====================================================================

    public void OnPointerEnter(PointerEventData eventData) { hovered = true; RefreshHover(); }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; RefreshHover(); }

    void RefreshHover()
    {
        if (IsActive) return;

        KillAndReset();
        seq = DOTween.Sequence()
            .Append(visual.DOScale(TargetScale, 0.15f).SetEase(Ease.OutBack))
            .SetUpdate(true)
            .SetLink(gameObject);
        if (visualGroup != null) seq.Join(visualGroup.DOFade(inactiveAlpha, 0.15f));
    }

    // =====================================================================
    // Helper
    // =====================================================================

    // Tween dihentikan tanpa diselesaikan, jadi tween baru lanjut mulus dari posisi sekarang.
    // Rotasi dan posisi label dikembalikan supaya sisa punch tidak tertinggal.
    void KillAndReset()
    {
        seq?.Kill();
        seq = null;
        visual.localRotation = Quaternion.identity;
        if (label != null) label.anchoredPosition = labelBasePos;
    }

    void SetAlpha(float a)
    {
        if (visualGroup != null) visualGroup.alpha = a;
    }
}