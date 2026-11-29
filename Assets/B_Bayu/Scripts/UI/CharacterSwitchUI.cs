using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// HUD ganti karakter versi simpel: potret karakter yang dipilih sedikit lebih besar.
/// - Tekan Q/E → sistem ganti karakter memanggil SetActive(index) dengan index karakter yang baru aktif.
/// - Klik potret → onPortraitClicked(index) dipanggil (dan langsung dipilih jika Select On Click aktif).
/// </summary>
public class CharacterSwitchUI : MonoBehaviour
{
    [Tooltip("Objek potret. Urutan: 0 = Bajo, 1 = Rinca, 2 = Ora. Jika ada komponen Button, potret bisa diklik.")]
    [SerializeField] RectTransform[] portraits;
    [SerializeField] int startIndex = 0;

    [Header("Ukuran")]
    [SerializeField] float selectedScale = 1.2f;
    [SerializeField] float normalScale = 1f;
    [SerializeField] float duration = 0.25f;

    [Header("Klik potret")]
    [Tooltip("Aktif: klik potret langsung membesarkan potret itu. Matikan jika sistem ganti karakter yang memanggil SetActive().")]
    [SerializeField] bool selectOnClick = true;
    [Tooltip("Dipanggil saat potret diklik, membawa index karakter. Hubungkan ke sistem ganti karakter.")]
    public UnityEvent<int> onPortraitClicked;

    public int ActiveIndex { get; private set; } = -1;

    void Awake()
    {
        for (int i = 0; i < portraits.Length; i++)
        {
            int index = i;   // salinan lokal supaya tiap tombol membawa index-nya sendiri
            if (portraits[i] != null && portraits[i].TryGetComponent(out Button button))
                button.onClick.AddListener(() => HandleClick(index));
        }
    }

    void Start() => SetActiveInstant(startIndex);

    /// <summary>Pilih karakter dengan animasi. Panggil dari sistem ganti karakter.</summary>
    public void SetActive(int index) => Apply(index, true);

    /// <summary>Pilih karakter tanpa animasi (mis. saat level dimulai).</summary>
    public void SetActiveInstant(int index) => Apply(index, false);

    /// <summary>Karakter berikutnya, kembali ke awal setelah yang terakhir (mis. tombol E).</summary>
    public void Next() => SetActive((ActiveIndex + 1) % portraits.Length);

    /// <summary>Karakter sebelumnya, pindah ke yang terakhir setelah yang pertama (mis. tombol Q).</summary>
    public void Previous() => SetActive((ActiveIndex - 1 + portraits.Length) % portraits.Length);

    void HandleClick(int index)
    {
        onPortraitClicked?.Invoke(index);
        if (selectOnClick) SetActive(index);
    }

    void Apply(int index, bool animate)
    {
        if (index < 0 || index >= portraits.Length) return;
        ActiveIndex = index;

        for (int i = 0; i < portraits.Length; i++)
        {
            RectTransform p = portraits[i];
            if (p == null) continue;

            float target = i == index ? selectedScale : normalScale;
            p.DOKill();

            if (animate)
                p.DOScale(target, duration).SetEase(Ease.OutBack).SetUpdate(true).SetLink(p.gameObject);
            else
                p.localScale = Vector3.one * target;
        }
    }
}