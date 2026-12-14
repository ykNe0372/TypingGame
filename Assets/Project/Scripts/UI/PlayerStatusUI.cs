using UnityEngine;
using UnityEngine.UI;

public class PlayerStatusUI : MonoBehaviour {
    [SerializeField] private Character _player;
    [Header("HP")]
    [SerializeField] private RectTransform _hpMask;
    [SerializeField] private Image _hpLiquidHead;
    [SerializeField] private GameObject _hpRightCap;
    [SerializeField] private float _hpBarMaxWidth;
    [SerializeField] private Material _hpLiquidMaterial;
    [Header("MP")]
    [SerializeField] private RectTransform _mpMask;
    [SerializeField] private Image _mpLiquidHead;
    [SerializeField] private GameObject _mpRightCap;
    [SerializeField] private float _mpBarMaxWidth;
    [SerializeField] private Material _mpLiquidMaterial;
    [Header("属性")]
    [SerializeField] private Image _elementIcon;
    [SerializeField] private Sprite _fireIcon;
    [SerializeField] private Sprite _iceIcon;
    [SerializeField] private Sprite _lightningIcon;
    private Vector3 _baseElementScale;
    private Color _baseElementColor;

    private void Awake() {
        _baseElementScale = _elementIcon != null ? _elementIcon.rectTransform.localScale : Vector3.one;
        _baseElementColor = _elementIcon != null ? _elementIcon.color : Color.white;
        _player.OnHPChanged += UpdateHP;
        _player.OnMPChanged += UpdateMP;
        _player.OnElementChanged += UpdateElement;
        UpdateElement(_player.CurrentElement);
    }

    public void ApplyHierarchyUI(HierarchyUISetting setting) {
        if (setting == null) return;

        if (_elementIcon == null) return;

        float scale = Mathf.Max(0.1f, setting.fontSizeScale);
        _elementIcon.rectTransform.localScale = _baseElementScale * scale;
        _elementIcon.color = setting.textColor;
    }

    private void OnDestroy() {
        _player.OnHPChanged -= UpdateHP;
        _player.OnMPChanged -= UpdateMP;
        _player.OnElementChanged -= UpdateElement;      
    }

    private void UpdateHP(float currentHP, float maxHP) {
        float rate = Mathf.Clamp01(currentHP / maxHP);
        RectTransform rect = _hpLiquidHead.rectTransform;
        
        Vector2 maskSize = _hpMask.sizeDelta;
        maskSize.x = _hpBarMaxWidth * rate;
        _hpMask.sizeDelta = maskSize;

        rect.anchoredPosition = new Vector2(maskSize.x + rect.rect.width / 2, rect.anchoredPosition.y);
        Material newHPLiquidMaterial = (rate >= 1.0f) ? null : _hpLiquidMaterial;
        _hpLiquidHead.material = newHPLiquidMaterial;

        _hpRightCap.SetActive(rate >= 1.0f);
    }

    private void UpdateMP(float currentMP, float maxMP) {
        float rate = Mathf.Clamp01(currentMP / maxMP);
        RectTransform rect = _mpLiquidHead.rectTransform;

        Vector2 maskSize = _mpMask.sizeDelta;
        maskSize.x = _mpBarMaxWidth * rate;
        _mpMask.sizeDelta = maskSize;

        rect.anchoredPosition = new Vector2(maskSize.x + rect.rect.width / 2, rect.anchoredPosition.y);
        Material newMPLiquidMaterial = (rate >= 1.0f) ? null : _mpLiquidMaterial;
        _mpLiquidHead.material = newMPLiquidMaterial;

        _mpRightCap.SetActive(rate >= 1.0f);
    }

    private void UpdateElement(ElementType element) {
        _elementIcon.sprite = element switch {
            ElementType.Fire => _fireIcon,
            ElementType.Ice => _iceIcon,
            ElementType.Lightning => _lightningIcon,
            _ => null
        };

        _elementIcon.enabled = _elementIcon.sprite != null;
    }
}