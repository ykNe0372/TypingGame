using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[Serializable]
public class Question {
    public string display;
    public string reading;
    public string ruby;
}

[Serializable]
public class QuestionList {
    public List<Question> questions;
}


[RequireComponent(typeof(AudioSource))]
public partial class TypingManager : MonoBehaviour {
    public AudioClip correct;
    public AudioClip wrong;

    [SerializeField] private TextAsset _questionJson;
    [SerializeField] private TextMeshProUGUI textJapanese;
    [SerializeField] private TextMeshProUGUI textRuby;
    [SerializeField] private TextMeshProUGUI textRoman;
    // [SerializeField] private TextMeshProUGUI textNext;
    [SerializeField] private int _minLength = 1;
    [SerializeField] private int _maxLength = 15;

    [SerializeField] private CombatSystem _combatSystem;

    private readonly TypingInput _typingInput = new();
    private InputManager _inputManager;
    private List<Question> _currentQuestions;
    private readonly List<Question> _filteredQuestions = new();
    private Question _currentQuestion;
    private readonly List<char> _roman = new();
    private int _romanIndex;
    private int _correctStreak;  // 連続正解数
    private int _bonusChain;     // ボーナス段階
    private int _nextQuestionIndex = -1;
    private bool _isRubyEnabled = true;

    AudioSource aud;

    private void Start() {
        aud = GetComponent<AudioSource>();
    
        LoadQuestionsFromJson();
        if (_currentQuestions == null || _currentQuestions.Count == 0) return;
        InitializeQuestion();
    }

    private void Awake() {
        _inputManager = FindFirstObjectByType<InputManager>();  // Start() よりも前に取る
        // if (textNext != null) textNext.gameObject.SetActive(visible);
    }

    private void OnEnable() {
        _inputManager.OnCharInput += OnTextInput;
        _inputManager.OnSpecialInput += OnSpecialInput;
        _combatSystem.OnBattleVictory += HandleBattleVictory;
        _combatSystem.OnBattleDefeat += HandleBattleDefeat;
    }

    private void OnDisable() {
        _inputManager.OnCharInput -= OnTextInput;
        _inputManager.OnSpecialInput -= OnSpecialInput;
        _combatSystem.OnBattleVictory -= HandleBattleVictory;
        _combatSystem.OnBattleDefeat -= HandleBattleDefeat;
    }

    private void HandleBattleVictory(BattleType _) {
        ResetTypingProgress();
    }

    private void HandleBattleDefeat() {
        ResetTypingProgress();
    }

    private void ResetTypingProgress() {
        _typingInput.Reset();
        _romanIndex = 0;
        textRoman.text = GenerateTextRoman();
    }

    private void OnTextInput(char c) {
        if (_combatSystem.State != CombatState.Playing) return;

        int result = _typingInput.Input(c);
        if (result > 0) _combatSystem.AddSpecialCharge(1);

        switch (result) {
            case 1: // 正解タイプ時
                ++_romanIndex;
                textRoman.text = GenerateTextRoman();
                aud.PlayOneShot(correct);
                break;
            case 2: // タイプ完了時
                InitializeQuestion();
                _combatSystem.RequestAttack();
                _combatSystem.NotifyWordCompleted();
                ++_correctStreak;

                if (_correctStreak >= 5) {
                    _correctStreak = 0;
                    _combatSystem.RequestBonusAttack(_bonusChain);
                    ++_bonusChain;
                    Debug.Log($"Bonus: {_bonusChain}");
                }
                break;
            case 0:
                aud.PlayOneShot(wrong);
                TypoContext typo = _combatSystem.NotifyTypo();
                if (typo.IsNegated) {  // レリックでタイプミスを無効化
                    Debug.Log("[Typo] Negated");
                    break;
                }

                _correctStreak = 0;
                _bonusChain = 0;
                Debug.Log("リセット");
                if (typo.SkipQuestion) InitializeQuestion();  // 攻撃失敗として次の文章へ
                break;
        }
    }

    void LoadQuestionsFromJson() {
        if (_questionJson == null) {
            Debug.LogError("JSONファイルが設定されていません。");
            return;
        }
        QuestionList data = JsonUtility.FromJson<QuestionList>(_questionJson.text);
        if (data == null || data.questions == null) {
            Debug.LogError("JSONファイルの読み込みに失敗しました。");
            return;
        }
        _currentQuestions = data.questions;
    }

    void FilterQuestions() {
        _filteredQuestions.Clear();
        foreach (var q in _currentQuestions) {
            int len = q.reading?.Length ?? 0;
            if (len >= _minLength && len <= _maxLength) {
                _filteredQuestions.Add(q);
            }
        }
        if (_filteredQuestions.Count == 0) Debug.LogWarning($"該当する問題無し（条件: {_minLength}-{_maxLength}）");
    }

    public void SetLengthRange(int min, int max) {
        if (min > max) {
            (min, max) = (max, min);
        }
        _minLength = Mathf.Max(1, min);
        _maxLength = Mathf.Max(_minLength, max);

        Debug.Log($"[DEBUG] minLength: {_minLength}, maxLength: {_maxLength}");

        _nextQuestionIndex = -1;
        InitializeQuestion();
    }

    // 問題切り替え（重複有）
    void InitializeQuestion() {
        FilterQuestions();

        // 次になる問題文を決定（1つ前の問題文とは重複しない）
        int questionCount = _filteredQuestions.Count;
        if (questionCount == 0) return;  // 条件に合う問題がない（FilterQuestions で警告済み）
        if (_nextQuestionIndex >= questionCount) _nextQuestionIndex = -1;
        int newIndex = (_nextQuestionIndex == -1)
            ? UnityEngine.Random.Range(0, questionCount) // 最初だけランダム
            : _nextQuestionIndex;                        // 二回目以降は next から

        // 現在の問題をセット
        _currentQuestion = _filteredQuestions[newIndex];
        Question question = _currentQuestion;

        var candidates = RomajiConverter.Convert(question.reading);
        _typingInput.SetCandidates(candidates);

        string displayRoman = candidates[0];
        _roman.Clear();
        _romanIndex = 0;
        foreach (char c in displayRoman) _roman.Add(c);
        _roman.Add('@');

        ApplyText();

        // 次の問題文を決定（今の問題文とは重複しない）
        int nextIndex;
        do {
            nextIndex = UnityEngine.Random.Range(0, questionCount);
        } while (questionCount > 1 && nextIndex == newIndex);

        // _lastQuestionIndex = newIndex;
        _nextQuestionIndex = nextIndex;

        // nextText に次の問題文を格納
        // textNext.text = _filteredQuestions[_nextQuestionIndex].display;  // インデックスは絞り込み後のリストのもの
    }

    private void ApplyText() {
        if (_currentQuestion == null) return;
        textJapanese.text = _currentQuestion.display;
        textRoman.text = GenerateTextRoman();
        if (_isRubyEnabled) textRuby.text = _currentQuestion.reading;
        else textRuby.text = "";
    }

    // ローマ字の表示を管理
    private string GenerateTextRoman() {
        string text = "<style=typed>";
        string current = _typingInput.GetCurrent();
        string candidate = _typingInput.GetCurrentCandidate();

        text += current;
        text += "</style><style=untyped>";
        text += candidate[current.Length..];
        text += "</style>";
        return text;
    }

    public void ShowCommandPrompt(string displayText, string readingText, string command, int typedCharacters) {
        int progress = Mathf.Clamp(typedCharacters, 0, command.Length);
        textJapanese.text = displayText;
        textRuby.text = readingText;
        textRoman.text = $"<style=typed>{command[..progress]}</style><style=untyped>{command[progress..]}</style>";
        // textNext.text = string.Empty;
    }

    private void OnSpecialInput() {
        _combatSystem.RequestChargedSpecialAttack();
    }

    // ▭▬▭▬▭▬▭▬▭▬▭▬▭▬▭▬▭▬▭  DEBUG MODE  ▭▬▭▬▭▬▭▬▭▬▭▬▭▬▭▬▭▬▭

    public void Debug_NextQuestion() {
        InitializeQuestion();
        Debug.Log($"[DEBUG] Next Question");
    }

    public void Debug_ForceBonus() {
        InitializeQuestion();
        _correctStreak = 0;
        _combatSystem.RequestBonusAttack(_bonusChain);
        ++_bonusChain;
        Debug.Log($"[DEBUG] Bonus: {_bonusChain}");
    }

    public void Debug_ToggleRuby() {
        _isRubyEnabled = !_isRubyEnabled;
        ApplyText();
        Debug.Log($"[DEBUG] Toggle Ruby");
    }
}
