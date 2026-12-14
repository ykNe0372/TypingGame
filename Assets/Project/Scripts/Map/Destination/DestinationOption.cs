using UnityEngine;
using TMPro;

public class DestinationOption : MonoBehaviour {
    [SerializeField] private TMP_Text _keyText;
    [SerializeField] private TMP_Text _destinationText;
    private float _baseKeyFontSize;
    private float _baseDestinationFontSize;
    private Vector3 _baseScale;

    private void Awake() {
        _baseKeyFontSize = _keyText != null ? _keyText.fontSize : 0f;
        _baseDestinationFontSize = _destinationText != null ? _destinationText.fontSize : 0f;
        _baseScale = transform.localScale;
    }

    public void ApplyHierarchyUI(HierarchyUISetting setting) {
        if (setting == null) return;

        float scale = Mathf.Max(0.1f, setting.fontSizeScale);
        transform.localScale = _baseScale * scale;
        if (_keyText != null) _keyText.fontSize = _baseKeyFontSize * scale;
        if (_destinationText != null) _destinationText.fontSize = _baseDestinationFontSize * scale;
    }

    // 追加：数字キーと行き先名を設定する
    public void Initialize(int key, string destinationName) {
        _keyText.text = key.ToString();
        _destinationText.text = destinationName;
    }
}