using UnityEngine;
using TMPro;

public class DamagePopup : MonoBehaviour {
    [SerializeField] private TextMeshProUGUI _text;
    [SerializeField, Header("表示時間")] private float _displayDuration = 1f;
    private float _baseFontSize;
    private Vector3 _baseScale;
    private Color _baseColor;
    private float _baseDisplayDuration;

    private void Awake() {
        _baseFontSize = _text != null ? _text.fontSize : 0f;
        _baseScale = transform.localScale;
        _baseColor = _text != null ? _text.color : Color.white;
        _baseDisplayDuration = _displayDuration;
    }

    public void ApplyHierarchyUI(HierarchyUISetting setting) {
        if (setting == null) return;

        _displayDuration = setting.informationDisplayTime > 0f
            ? setting.informationDisplayTime
            : _baseDisplayDuration;
        float scale = Mathf.Max(0.1f, setting.fontSizeScale);
        transform.localScale = _baseScale * scale;

        if (_text != null) {
            _text.fontSize = _baseFontSize * scale;
            _text.color = setting.textColor;
        }
    }

    public void Initialize(float damage) {
        Initialize(damage.ToString());
    }

    public void Initialize(string text) {
        _text.text = text;
        Destroy(gameObject, _displayDuration);
    }
}