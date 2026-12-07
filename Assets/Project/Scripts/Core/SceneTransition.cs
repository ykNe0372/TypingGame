using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneTransition : MonoBehaviour {
    private const float FadeOutDuration = 0.5f;
    private const float FadeInDuration = 0.5f;
    private const float StartSlideDuration = 0.35f;
    private const float StartPauseDuration = 0.15f;

    private static SceneTransition _instance;

    private CanvasGroup _fadeGroup;
    private RectTransform _startBannerTransform;
    private GameObject _startBanner;

    public static bool IsBattleInputEnabled { get; private set; } = true;

    private void Awake() {
        if (_instance != null && _instance != this) {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
        CreateOverlay();
    }

    private void OnDestroy() {
        if (_instance == this) _instance = null;
    }

    public static void FadeOutAndLoad(string sceneName) {
        GetOrCreate();
        FadeOut(() => SceneManager.LoadScene(sceneName));
    }

    public static void FadeOut(Action onComplete) {
        SceneTransition transition = GetOrCreate();
        IsBattleInputEnabled = false;
        transition._startBanner.SetActive(false);
        transition._fadeGroup.blocksRaycasts = true;
        transition._fadeGroup.DOKill();
        transition._fadeGroup.DOFade(1, FadeOutDuration)
            .SetUpdate(true)
            .OnComplete(() => onComplete?.Invoke());
    }

    public static void FadeIn() {
        if (_instance == null) {
            IsBattleInputEnabled = true;
            return;
        }

        SceneTransition transition = _instance;
        transition._fadeGroup.DOKill();
        transition._fadeGroup.DOFade(0, FadeInDuration)
            .SetUpdate(true)
            .OnComplete(() => {
                transition._fadeGroup.blocksRaycasts = false;
                IsBattleInputEnabled = true;
            });
    }

    public static void FadeInAndShowStart(Action onStart) {
        SceneTransition transition = GetOrCreate();
        IsBattleInputEnabled = false;
        transition._startBanner.SetActive(false);
        transition._fadeGroup.DOKill();
        transition._fadeGroup.alpha = 1;
        transition._fadeGroup.blocksRaycasts = true;
        transition._fadeGroup.DOFade(0, FadeInDuration)
            .SetUpdate(true)
            .OnComplete(() => transition.StartBanner(onStart));
    }

    public static void RevealImmediately() {
        if (_instance == null) {
            IsBattleInputEnabled = true;
            return;
        }

        _instance._fadeGroup.DOKill();
        _instance._fadeGroup.alpha = 0;
        _instance._fadeGroup.blocksRaycasts = false;
        _instance._startBanner.SetActive(false);
        IsBattleInputEnabled = true;
    }

    private static SceneTransition GetOrCreate() {
        if (_instance != null) return _instance;

        GameObject transitionObject = new("SceneTransition");
        return transitionObject.AddComponent<SceneTransition>();
    }

    private void CreateOverlay() {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = short.MaxValue;

        GameObject fadeObject = new("FadeOverlay", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        fadeObject.transform.SetParent(transform, false);

        RectTransform fadeTransform = fadeObject.GetComponent<RectTransform>();
        fadeTransform.anchorMin = Vector2.zero;
        fadeTransform.anchorMax = Vector2.one;
        fadeTransform.offsetMin = Vector2.zero;
        fadeTransform.offsetMax = Vector2.zero;

        fadeObject.GetComponent<Image>().color = Color.black;
        _fadeGroup = fadeObject.GetComponent<CanvasGroup>();
        _fadeGroup.alpha = 0;

        CreateStartBanner();
    }

    private void CreateStartBanner() {
        _startBanner = new GameObject("StartBanner", typeof(RectTransform), typeof(Image));
        _startBanner.transform.SetParent(transform, false);
        _startBannerTransform = _startBanner.GetComponent<RectTransform>();
        _startBannerTransform.anchorMin = new Vector2(0.5f, 0.5f);
        _startBannerTransform.anchorMax = new Vector2(0.5f, 0.5f);
        _startBannerTransform.sizeDelta = new Vector2(500, 160);

        Image bannerImage = _startBanner.GetComponent<Image>();
        bannerImage.color = Color.white;
        bannerImage.raycastTarget = false;

        GameObject labelObject = new("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(_startBanner.transform, false);
        RectTransform labelTransform = labelObject.GetComponent<RectTransform>();
        labelTransform.anchorMin = Vector2.zero;
        labelTransform.anchorMax = Vector2.one;
        labelTransform.offsetMin = Vector2.zero;
        labelTransform.offsetMax = Vector2.zero;

        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = "START";
        label.font = TMP_Settings.defaultFontAsset;
        label.fontSize = 88;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.black;
        label.raycastTarget = false;
        _startBanner.SetActive(false);
    }

    private void StartBanner(Action onStart) {
        float halfScreenWidth = Screen.width * 0.5f;
        float halfBannerWidth = _startBannerTransform.rect.width * 0.5f;
        _startBannerTransform.anchoredPosition = new Vector2(-halfScreenWidth - halfBannerWidth, 0);
        _startBanner.SetActive(true);

        Sequence sequence = DOTween.Sequence().SetUpdate(true);
        sequence.Append(_startBannerTransform.DOAnchorPosX(0, StartSlideDuration).SetEase(Ease.OutCubic));
        sequence.AppendInterval(StartPauseDuration);
        sequence.Append(_startBannerTransform.DOAnchorPosX(halfScreenWidth + halfBannerWidth, StartSlideDuration)
            .SetEase(Ease.InCubic));
        sequence.OnComplete(() => _startBanner.SetActive(false));

        _fadeGroup.blocksRaycasts = false;
        IsBattleInputEnabled = true;
        onStart?.Invoke();
    }
}
