using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class HierarchyUISetting {
    [Min(1)] public int hierarchyNumber = 1;
    [Min(0f), Tooltip("ダメージポップアップ・必殺技チャージ通知の表示時間。0で各要素の既定値を使用")]
    public float informationDisplayTime = 0f;
    [Min(0.1f), Tooltip("UI1の文字サイズを基準にした倍率")]
    public float fontSizeScale = 1f;
    public Color textColor = Color.white;
    [Tooltip("キャラクターの基準ローカル座標からのY方向オフセット")]
    public float playerCharacterOffsetY = 0f;
}

[CreateAssetMenu(menuName = "TypingGame/UI/Hierarchy UI Config", fileName = "HierarchyUIConfig")]
public class HierarchyUIConfig : ScriptableObject {
    [SerializeField] private List<HierarchyUISetting> _settings = new();

    public HierarchyUISetting GetSetting(int hierarchyNumber) {
        if (_settings == null) return null;

        foreach (HierarchyUISetting setting in _settings) {
            if (setting != null && setting.hierarchyNumber == hierarchyNumber) return setting;
        }
        return null;
    }
}
