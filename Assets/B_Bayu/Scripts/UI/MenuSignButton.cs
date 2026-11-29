using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Tombol berbentuk papan rambu kayu (Start game, Settings, Quit).
/// - Muncul seperti baru dipaku, miring sedikit saat disorot, bergoyang saat diklik, jatuh saat menu ditutup.
/// - Opsi "nudge": papan sesekali bergeser ke arah yang ditunjuk (cocok untuk Start game).
/// Animasi diterapkan ke child "Visual" supaya area klik tidak ikut bergerak.
/// </summary>
[RequireComponent(typeof(Button))]
public class MenuSignButton : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    [Tooltip("Child berisi gambar papan + teks. Pivot (0.5, 0.5).")]
    [SerializeField] RectTransform visual;

    [Header("Hover")]
    [SerializeField] float hoverScale = 1.08f;
    [Tooltip("Kemiringan saat disorot (derajat). Negatif = miring ke kanan.")]
    [SerializeField] float hoverTilt = -3f;

    [Header("Nudge (menunjuk arah)")]
    [SerializeField] bool nudge = false;
    [SerializeField] Vector2 nudgeOffset = new Vector2(12f, 0f);
    [SerializeField] float nudgeInterval = 1.8f;

    /// <summary>Dipanggil saat tombol diklik. Ditangani oleh MainMenuKomoGos.</summary>
    public event Action Clicked;

    Button button;
    Tween feelTween;
    Tween nudgeTween;
    Vector2 basePos;
    bool locked = true;
    bool highlighted;

    void Awake()
    {
        button = GetComponent<Button>();
        if (visual == null) visual = (RectTransform)transform;
        basePos = visual.anchoredPosition;
        button.onClick.AddListener(HandleClick);
    }

    void OnDestroy()
    {
        if (button != null) button.onClick.RemoveListener(HandleClick);
    }

    // =====================================================================
    // Dipanggil oleh controller menu
    // =====================================================================

    public void HideInstant()
    {
        Lock();
        StopNudge();
        visual.anchoredPosition = basePos;
        visual.localScale = Vector3.zero;
        visual.localRotation = Quaternion.identity;
    }

    public void Lock()
    {
        locked = true;
        highlighted = false;
        KillFeel();
    }

    public void Unlock()
    {
        locked = false;
        if (nudge) StartNudge();
    }

    /// <summary>Muncul seperti baru dipaku: membesar sambil berputar, sedikit melewati ukuran, lalu menetap.</summary>
    public Tween Appear()
    {
        Lock();
        visual.anchoredPosition = basePos;
        visual.localScale = Vector3.zero;
        visual.localEulerAngles = new Vector3(0f, 0f, -25f);

        return DOTween.Sequence()
            .Append(visual.DOScale(1.12f, 0.35f).SetEase(Ease.OutQuad))
            .Join(visual.DOLocalRotate(new Vector3(0f, 0f, 5f), 0.35f).SetEase(Ease.OutQuad))
            .Append(visual.DOScale(1f, 0.15f).SetEase(Ease.InOutSine))
            .Join(visual.DOLocalRotate(Vector3.zero, 0.15f).SetEase(Ease.InOutSine));
    }

    /// <summary>Terlepas dan jatuh ke bawah sambil berputar.</summary>
    public Tween Fall(float angle)
    {
        Lock();
        StopNudge();

        return DOTween.Sequence()
            .Append(visual.DOAnchorPosY(basePos.y + 12f, 0.13f).SetEase(Ease.OutQuad))
            .Append(visual.DOAnchorPosY(basePos.y - 420f, 0.52f).SetEase(Ease.InQuad))
            .Join(visual.DOLocalRotate(new Vector3(0f, 0f, angle), 0.52f).SetEase(Ease.InQuad));
    }

    public void StartNudge()
    {
        StopNudge();
        nudgeTween = DOTween.Sequence()
            .AppendInterval(nudgeInterval)
            .Append(visual.DOPunchAnchorPos(nudgeOffset, 0.5f, 3, 0.5f))
            .SetLoops(-1)
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    public void StopNudge()
    {
        if (nudgeTween == null) return;
        nudgeTween.Kill();
        nudgeTween = null;
        visual.anchoredPosition = basePos;
    }

    // =====================================================================
    // Hover / select (mouse dan gamepad)
    // =====================================================================

    public void OnPointerEnter(PointerEventData eventData) => SetHighlighted(true);
    public void OnPointerExit(PointerEventData eventData) => SetHighlighted(false);
    public void OnSelect(BaseEventData eventData) => SetHighlighted(true);
    public void OnDeselect(BaseEventData eventData) => SetHighlighted(false);

    void SetHighlighted(bool on)
    {
        if (locked || highlighted == on) return;
        highlighted = on;
        KillFeel();

        float duration = on ? 0.24f : 0.18f;
        Ease ease = on ? Ease.OutBack : Ease.OutQuad;

        feelTween = DOTween.Sequence()
            .Append(visual.DOScale(on ? hoverScale : 1f, duration).SetEase(ease))
            .Join(visual.DOLocalRotate(new Vector3(0f, 0f, on ? hoverTilt : 0f), duration).SetEase(ease))
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    // =====================================================================
    // Klik
    // =====================================================================

    void HandleClick()
    {
        if (locked) return;

        KillFeel();
        visual.localScale = Vector3.one * (highlighted ? hoverScale : 1f);
        visual.localEulerAngles = new Vector3(0f, 0f, highlighted ? hoverTilt : 0f);

        // Papan bergoyang seperti kayu yang diketuk
        feelTween = DOTween.Sequence()
            .Append(visual.DOPunchScale(new Vector3(0.12f, -0.1f, 0f), 0.3f, 5, 0.5f))
            .Join(visual.DOPunchRotation(new Vector3(0f, 0f, 7f), 0.45f, 6, 0.5f))
            .SetUpdate(true)
            .SetLink(gameObject);

        Clicked?.Invoke();
    }

    void KillFeel()
    {
        feelTween?.Kill();
        feelTween = null;
    }
}