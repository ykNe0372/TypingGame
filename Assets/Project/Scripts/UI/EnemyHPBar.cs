using UnityEngine;
using UnityEngine.UI;

public class EnemyHPBar : MonoBehaviour {
    [SerializeField] private RectTransform _hpMask;
    [SerializeField] private Image _hpLiquidHead;
    [SerializeField] private GameObject _hpRightCap;
    [SerializeField] private float _hpBarMaxWidth;
    [SerializeField] private Material _hpLiquidMaterial;

    private Character _character;

    public void Initialize(Character character) {
        if (_character != null) _character.OnHPChanged -= UpdateHP;

        _character = character;
        if (_character == null) {
            Debug.LogError("EnemyHPBar requires a Character reference.", this);
            return;
        }

        _character.OnHPChanged += UpdateHP;
        UpdateHP(_character.CurrentHP, _character.MaxHP);
    }

    private void OnDestroy() {
        if (_character != null) _character.OnHPChanged -= UpdateHP;
    }

    private void UpdateHP(float currentHP, float maxHP) {
        float rate = maxHP > 0f ? Mathf.Clamp01(currentHP / maxHP) : 0f;
        RectTransform rect = _hpLiquidHead.rectTransform;

        Vector2 maskSize = _hpMask.sizeDelta;
        maskSize.x = _hpBarMaxWidth * rate;
        _hpMask.sizeDelta = maskSize;

        rect.anchoredPosition = new Vector2(maskSize.x + rect.rect.width / 2f, rect.anchoredPosition.y);
        _hpLiquidHead.material = rate >= 1f ? null : _hpLiquidMaterial;
        _hpRightCap.SetActive(rate >= 1f);
    }
}
