using System;
using System.Collections.Generic;
using UnityEngine;

public class Character : MonoBehaviour {
    private const int SpecialChargePerLevel = 100;

    [SerializeField] private CharacterBaseStatus _baseStatus;   // 基礎ステータス
    [SerializeField] private EvasionSettings _evasionSettings;  // 回避関連の値の設定
    [SerializeField] private List<RelicData> _relics;           // レリック
    [SerializeField] private List<SkillData> _skills;
    [SerializeField] private List<BonusAttackData> _bonusAttacks;
    [SerializeField] private List<SpecialAttackData> _specialAttacks;
    [SerializeField] private ElementType _currentElement = ElementType.None;
    [SerializeField] private Sprite _burnStatusSprite;
    [SerializeField] private Sprite _freezeStatusSprite;
    [SerializeField] private Sprite _shockStatusSprite;
    [SerializeField, Range(0f, 1f)] private float _statusOverlayOpacity = 0.35f;

    private StatusManager _statusManager;
    private SpriteRenderer _characterSpriteRenderer;
    private readonly Dictionary<StatusEffectType, SpriteRenderer> _statusOverlayRenderers = new();
    private readonly ItemInventory _itemInventory = new();
    private readonly SubItemInventory _subInventory = new();
    private readonly List<RelicEffect> _relicEffects = new();        // レリック効果
    private readonly List<Effect> _growthItemEffects = new();        // 強化アイテムによるステータス上昇
    private readonly List<BuffInstance> _tempBuffs = new();          // 一時的なバフデバフ
    private readonly List<OnAttackEffect> _attackEffects = new();    // 攻撃命令を受けた際に発動する効果
    private readonly List<OnDamageEffect> _damageEffects = new();    // ダメージを与えた際に発動する効果
    private readonly List<OnDamagedEffect> _damagedEffects = new();  // ダメージを受けた際に発動する効果
    private readonly List<OnDodgeEffect> _dodgeEffects = new();      // 回避が発動した際に発動する効果
    private readonly List<TemporaryStatusBonus> _temporaryStatusBonuses = new();
    private CombatSystem _combatSystems;
    private float _currentHP;
    private float _currentMP;
    private bool _isDead;
    private bool _isInvulnerable;
    private float _regenTimer = 0f;
    private int _currentSkillIndex = 0;
    private int _specialChargePoints;
    private EffectHooks _hooks;                                      // 強化アイテム / レリックのフック
    private readonly EffectStateStore _effectStates = new();          // 効果ごとの実行時状態
    private readonly HashSet<StatusType> _statusHookGuard = new();    // ステータス補正フックの再帰防止

    public float MaxHP => GetFinalStatus(StatusType.MaxHP);
    public float MaxMP => GetFinalStatus(StatusType.MaxMP);
    public float CurrentHP => _currentHP;
    public float CurrentMP => _currentMP;
    public EffectHooks Hooks => _hooks ??= new EffectHooks(this);
    public EffectStateStore EffectStates => _effectStates;
    public bool IsDead => _isDead;
    public EvasionSettings EvasionSettings => _evasionSettings;
    public IReadOnlyList<SkillData> Skills => _skills;
    public IReadOnlyList<RelicData> Relics => _relics;
    public SkillData CurrentSkill => _skills[_currentSkillIndex];
    public int CurrentSkillIndex => _currentSkillIndex;
    public int SpecialLevel => _specialChargePoints / SpecialChargePerLevel;
    public ElementType CurrentElement => _currentElement;
    public ItemInventory Inventory => _itemInventory;
    public SubItemInventory SubInventory => _subInventory;
    public IReadOnlyList<OnAttackEffect> AttackEffects => _attackEffects;
    public IReadOnlyList<OnDamageEffect> DamageEffects => _damageEffects;

    public event Action<Character> OnDead;
    public event Action<float, float> OnHPChanged;
    public event Action<float, float> OnMPChanged;
    public event Action<DamageContext> OnDamaged;
    public event Action<DamageContext> OnDamageBlocked;
    public event Action<DamageContext> OnDodged;
    public event Action<ElementType> OnElementChanged;
    public event Action<int> OnSkillChanged;
    public event Action<int> OnSpecialLevelCharged;
    public event Action<StatusEffectType> OnStatusEffectApplied;

    private void Awake() {
        _statusManager = new StatusManager(this);
        InitializeStatusEffectVisuals();

        foreach (var item in _startItems) AddItem(item);  // 初期アイテム（多分デバッグのみ）
        
        BuildEffectList();
        InitializeHP();
        InitializeMP();
    }

    private void Update() {
        if (_combatSystems != null && _combatSystems.State == CombatState.Playing) UpdateMPRegeneration();
        else _regenTimer = 0f;

        UpdateStatusEffects();
        UpdateStatusEffectVisuals();
    }

    private void InitializeStatusEffectVisuals() {
        _characterSpriteRenderer = GetComponent<SpriteRenderer>();
        if (_characterSpriteRenderer == null || _characterSpriteRenderer.sprite == null) return;

        CreateStatusOverlay(StatusEffectType.Burn, _burnStatusSprite);
        CreateStatusOverlay(StatusEffectType.Freeze, _freezeStatusSprite);
        CreateStatusOverlay(StatusEffectType.Shock, _shockStatusSprite);
    }

    private void CreateStatusOverlay(StatusEffectType type, Sprite sprite) {
        if (sprite == null) {
            Debug.LogWarning($"{name} is missing the {type} status overlay sprite.", this);
            return;
        }

        var overlayObject = new GameObject($"{type} Status Overlay");
        overlayObject.transform.SetParent(transform, false);

        var overlayRenderer = overlayObject.AddComponent<SpriteRenderer>();
        overlayRenderer.sprite = sprite;
        overlayRenderer.sortingLayerID = _characterSpriteRenderer.sortingLayerID;
        overlayRenderer.sortingOrder = _characterSpriteRenderer.sortingOrder + 1;
        overlayRenderer.color = new Color(1f, 1f, 1f, Mathf.Clamp01(_statusOverlayOpacity));
        overlayRenderer.enabled = false;

        Vector3 overlayScale = new(
            _characterSpriteRenderer.sprite.bounds.size.x / sprite.bounds.size.x,
            _characterSpriteRenderer.sprite.bounds.size.y / sprite.bounds.size.y,
            1f
        );
        overlayObject.transform.localScale = overlayScale;
        overlayObject.transform.localPosition =
            _characterSpriteRenderer.sprite.bounds.center - Vector3.Scale(sprite.bounds.center, overlayScale);

        _statusOverlayRenderers.Add(type, overlayRenderer);
    }

    private void UpdateStatusEffectVisuals() {
        foreach (var overlay in _statusOverlayRenderers) {
            overlay.Value.enabled = _statusManager.Get(overlay.Key) != null;
        }
    }

    public void Initialize() {
        InitializeHP();
        InitializeMP();
        _isDead = false;
    }

    private void InitializeHP() {
        _currentHP = MaxHP;
    }

    private void InitializeMP() {
        _currentMP = Mathf.FloorToInt(MaxMP);
    }

    public void SetCombatSystem(CombatSystem combatSystem) {
        _combatSystems = combatSystem;
    }

    // ステータスごとに補正値を合計する
    public void AddTemporaryStatusBonus(object source, StatusType statusType, float amount) {
        var bonus = _temporaryStatusBonuses.Find(
            x => ReferenceEquals(x.Source, source) && x.StatusType == statusType
        );

        if (bonus != null) bonus.Add(amount);
        else _temporaryStatusBonuses.Add(
            new TemporaryStatusBonus(source, statusType, amount)
        );
    }

    public float GetTemporaryStatusBonus(StatusType statusType) {
        float total = 0f;
        foreach (var bonus in _temporaryStatusBonuses) {
            if (bonus.StatusType == statusType) total += bonus.Value;
        }

        return total;
    }

    // 発生元ごとに補正を切れるように
    public void ResetTemporaryStatusBonuses(object source) {
        _temporaryStatusBonuses.RemoveAll(x => ReferenceEquals(x.Source, source));
        Debug.Log("Reset TemporaryStatusBonus.");
    }

    // 強化アイテム一覧、レリック効果
    private void BuildEffectList() {
        if (_itemInventory == null) return;
        
        _growthItemEffects.Clear();
        _attackEffects.Clear();
        _damageEffects.Clear();
        _damagedEffects.Clear();
        _dodgeEffects.Clear();
        _relicEffects.Clear();

        foreach (var item in _itemInventory.Items) {
            foreach (var effect in item.GetEffects()) {
                if (effect is OnAttackEffect attackEffect) _attackEffects.Add(attackEffect);
                else if (effect is OnDamagedEffect damagedEffect) _damagedEffects.Add(damagedEffect);
                else if (effect is OnDamageEffect damageEffect) _damageEffects.Add(damageEffect);
                else if (effect is OnDodgeEffect dodgeEffect) _dodgeEffects.Add(dodgeEffect);
                else _growthItemEffects.Add(effect);
            }
        }

        foreach (var relic in _relics) {
            if (relic == null) continue;
            foreach (var effect in relic.GetEffects()) {
                if (effect != null) _relicEffects.Add(effect);
            }
        }

        // フック対象を再構築（レリック → 強化アイテムの順に呼ばれる）
        var hookSources = new List<object>(_relicEffects);
        foreach (var item in _itemInventory.Items) hookSources.AddRange(item.GetEffects());
        Hooks.Rebuild(hookSources);
    }

    // レリック装備用
    public bool EquipRelic(RelicData relic) {
        // 付け替え時は旧レリックの効果を外す
        if (relic == null || _relics.Count >= GameConstants.Player.MaxRelicCount) return false;
        _relics.Add(relic);

        foreach (var effect in relic.GetEffects()) {
            if (effect != null) effect.OnEquip(this);
        }
        BuildEffectList();  // レリック効果をステータス・フックに反映
        Debug.Log($"[Relic] Get Relic: {relic.RelicName}");
        return true;
    }

    // public bool HasRelic() {
    //     return _relics != null;
    // }

    public void AddItem(GrowthItem item) {
        if (_itemInventory.HasSpace()) {
            _itemInventory.AddItem(item);
            BuildEffectList();  // 効果一覧を再構築
            Debug.Log($"[Inventory] Get Item: {item.ItemName}");
            return;
        }

        if (_subInventory.HasSpace()) {
            _subInventory.AddItem(item);
            Debug.Log($"[SubInventory] Get Item: {item.ItemName}");
            return;
        }

        Debug.Log($"Item Discarded: {item.ItemName}");
    }

    public void RemoveItem(GrowthItem item) {
        if (_subInventory.RemoveItem(item)) {
            BuildEffectList();
            Debug.Log($"[SubInventory] Remove Item: {item.ItemName}");
            return;
        }
        if (_itemInventory.RemoveItem(item)) {
            BuildEffectList();
            Debug.Log($"[Inventory] Remove Item: {item.ItemName}");
            return;
        }
    }

    public int CountItemsByRarity(ItemRarity rarity) {
        return _itemInventory.CountByRarity(rarity) + _subInventory.CountByRarity(rarity);
    }

    // 指定レアリティのアイテムを取得
    public List<GrowthItem> GetItemsByRarity(ItemRarity rarity, int count) {
        List<GrowthItem> result = new();
        foreach (var item in _subInventory.GetItemsByRarity(rarity)) {
            result.Add(item);
            if (result.Count >= count) return result;
        }

        // 不足分はメインインベントリから
        foreach (var item in _itemInventory.GetItemsByRarity(rarity)) {
            result.Add(item);
            if (result.Count >= count) return result;
        }

        return result;
    }

    // 仮実装（本実装でアイテム一覧を返してプレイヤーが選べるようにする）
    public GrowthItem SelectPaymentItem() {
        if (_subInventory.Count > 0) return _subInventory.Items[0];
        if (_itemInventory.Count > 0) return _itemInventory.Items[0];
        return null;
    }

    public void AddBuff(BuffData data) {
        _tempBuffs.Add(new BuffInstance(data));

        // Debug.Log($"[DEBUG] PhysicalAttack: {GetFinalStatus(StatusType.PhysicalAttack)}");
        // Debug.Log($"[DEBUG] MagicAttack: {GetFinalStatus(StatusType.MagicAttack)}");
    }

    private void RemoveExpiredBuffs() {
        for (int i=_tempBuffs.Count-1; i>=0; --i) {
            if (!_tempBuffs[i].Duration.IsExpired) continue;

            Debug.Log($"Buff Expired: {_tempBuffs[i].Data.BuffName}");
            _tempBuffs.RemoveAt(i);
        }
    }

    public void OnBattleEnd() {
        foreach (var buff in _tempBuffs) buff.Duration.OnBattleEnd();  // BuffDuration に通知
        RemoveExpiredBuffs();
    }

    public void TickBuffs(float deltaTime) {
        foreach (var buff in _tempBuffs) buff.Duration.Tick(deltaTime);
        RemoveExpiredBuffs();
    }

    public void NotifyAttack() {
        foreach (var buff in _tempBuffs) buff.Duration.OnAttack();
        RemoveExpiredBuffs();
    }

    public void NotifyDamaged() {
        foreach (var buff in _tempBuffs) buff.Duration.OnDamaged();
        RemoveExpiredBuffs();
    }

    public float GetAddBuffTotal(StatusType statusType) {
        float totalAdd = 0f;
        
        foreach (var buff in _tempBuffs) {
            foreach (var modifier in buff.Data.Modifiers) {
                if (modifier.StatusType == statusType && modifier.BuffType == BuffType.Adding) totalAdd += modifier.Value;
            }
        }

        return totalAdd;
    }

    public float GetMultiBuffTotal(StatusType statusType) {
        float totalMultiplier = 1f;

        foreach (var buff in _tempBuffs) {
            foreach (var modifier in buff.Data.Modifiers) {
                if (modifier.StatusType == statusType && modifier.BuffType == BuffType.Multiplier) totalMultiplier *= modifier.Value;
            }
        }

        return totalMultiplier;
    }

    public float GetFinalStatus(StatusType type) {
        float baseValue = _baseStatus.GetStatus(type);
        float bonus = 0f;
        
        foreach (var effect in _growthItemEffects) bonus += effect.GetStatusBonus(type);
        foreach (var effect in _relicEffects) bonus += effect.GetStatusBonus(type);
        
        // 強化アイテム / レリックによる動的な補正（HP 割合・スタック数などに応じて変わるもの）
        float hookAdd = 0f;
        float hookMultiplier = 1f;
        if (_statusHookGuard.Add(type)) {  // 同じステータスの再帰計算では補正をかけない
            try { Hooks.ModifyStatus(type, ref hookAdd, ref hookMultiplier); }
            finally { _statusHookGuard.Remove(type); }
        }

        float value =  baseValue + bonus + GetAddBuffTotal(type) + hookAdd;
        value *= GetMultiBuffTotal(type) * hookMultiplier;

        foreach (var s in _statusManager.Effects) {
            value = s.Data.behaviour.ModifyStat(type, value, s);

            // 状態異常の付与者が持つ「状態異常の相手を弱体化する」効果
            if (s.Source != null && s.Source != this) value = s.Source.Hooks.ModifyAfflictedTargetStatus(this, s, type, value);
        }

        return value;
    }

    public float GetFinalStEParameter(StatusEffectType type, StatusEffectParameter parameter, float baseValue) {
    float adding = 0f;
    float multiplier = 1f;
    var modifiers = new List<StatusEffectModifier>();

    foreach (var effect in _growthItemEffects) {
        effect.GetStatusEffectModifiers(modifiers);
    }

    // foreach (var effect in _relicEffects) {
    //     effect.GetStatusEffectModifiers(modifiers);
    // }

    foreach (var modifier in modifiers) {
        if (modifier.StatusEffectType != type) continue;
        if (modifier.Parameter != parameter) continue;

        switch (modifier.BuffType) {
            case BuffType.Adding:
                adding += modifier.Value;
                break;

            case BuffType.Multiplier:
                multiplier *= modifier.Value;
                break;
        }
    }

    return (baseValue + adding) * multiplier;
}

    public BonusAttackData GetBonusAttack(int chain) {
        if (_bonusAttacks.Count == 0) return null;

        int index = chain % _bonusAttacks.Count;
        return _bonusAttacks[index];
    }

    public SpecialAttackData GetSpecialAttack(int level) {
        if (_specialAttacks == null || level < 1 || level > _specialAttacks.Count) return null;

        return _specialAttacks[level - 1];
    }

    public void AddSpecialCharge(int amount) {
        if (amount <= 0 || _specialAttacks == null || _specialAttacks.Count == 0) return;

        int previousLevel = SpecialLevel;
        int maxCharge = _specialAttacks.Count * SpecialChargePerLevel;
        _specialChargePoints = Mathf.Min(_specialChargePoints + amount, maxCharge);
        int currentLevel = SpecialLevel;

        for (int level = previousLevel + 1; level <= currentLevel; ++level) {
            OnSpecialLevelCharged?.Invoke(level);
        }
    }

    public void ClearSpecialCharge() {
        _specialChargePoints = 0;
    }

    public void TriggerAttack(AttackContext ctx) {
        if (_isDead) return;

        AttackExecutor.Execute(ctx);
    }

    // ダメージ適応（仮）
    public void TakeDamage(DamageContext ctx) {
        if (_isInvulnerable) {
            ctx.ActualDamage = 0;
            OnDamageBlocked?.Invoke(ctx);
            return;
        }

        bool wasDead = _isDead;
        if (!wasDead) Hooks.ModifyIncomingDamage(ctx);  // 被ダメージ補正（無敵・軽減・食いしばりなど）

        if (!ctx.IsEnvironmentDamage) {   
            foreach (var effect in _damagedEffects) effect.OnDamaged(ctx);
        }

        for (int i=_statusManager.Effects.Count-1; i>=0; --i) {  // 要素を削除しても大丈夫なように逆順にする 
            var status = _statusManager.Effects[i];
            status.Data.behaviour.OnDamage(this, status, ctx);
        }

        int damage = Mathf.FloorToInt(Mathf.Max(0f, ctx.FinalDamage));
        ctx.ActualDamage = Mathf.Min(damage, Mathf.FloorToInt(_currentHP));
        _currentHP -= ctx.ActualDamage;
        _currentHP = Mathf.Max(0, _currentHP);

        if (_currentHP <= 0) Die();

        OnHPChanged?.Invoke(_currentHP, MaxHP);
        OnDamaged?.Invoke(ctx);
        Debug.Log($"{name} HP: {_currentHP}/{MaxHP}");

        if (wasDead) return;
        bool killed = _isDead;
        Hooks.AfterDamaged(ctx);
        if (ctx.Attacker != null && ctx.Attacker != this) {
            if (killed) ctx.Attacker.Hooks.Kill(ctx);
            else ctx.Attacker.Hooks.DealtDamage(ctx);
        }
    }

    public void TriggerDodge(DamageContext ctx) {
        if (_isDead) return;
        foreach (var effect in _dodgeEffects) effect.OnDodge(ctx);
        Hooks.Dodge(ctx);
        OnDodged?.Invoke(ctx);
    }

    public void SetInvulnerable(bool isInvulnerable) {
        _isInvulnerable = isInvulnerable;
    }

    public void TakePercentDamage(float percent) {
        float damage = MaxHP * (percent / 100f);
        if (_currentHP <= damage) return;

        var dmgCtx = DamageContextFactory.CreateFixed(null, this, damage, true);
        TakeDamage(dmgCtx);
        OnHPChanged?.Invoke(_currentHP, MaxHP);
    }

    public void ConsumePercentMP(float percent) {
        float consume = MaxMP * (percent / 100f);
        if (_currentMP < consume) return;

        TryConsumeMP(Mathf.FloorToInt(consume));
        OnMPChanged?.Invoke(_currentMP, MaxMP);
    }

    private void Die() {
        if (_isDead) return;
        
        _isDead = true;
        OnDead?.Invoke(this);

        // TODO: 死亡アニメーション・死亡エフェクトの再生など
        gameObject.SetActive(false); // 仮実装
    }
    
    // 数字キーで技を変える
    public void ChangeSkill(int index) {
        if (index < 0 || index >= _skills.Count) return;
        _currentSkillIndex = index;

        OnSkillChanged.Invoke(index);
        Debug.Log($"Skill Changed: {CurrentSkill.skillName}");
    }

    // 属性を次に回す（無→炎→氷→電→無→...）
    public void CycleElement() {
        int next = ((int)_currentElement + 1) % Enum.GetValues(typeof(ElementType)).Length;
        _currentElement = (ElementType)next;

        OnElementChanged.Invoke(_currentElement);
        Debug.Log($"Element Changed: {_currentElement}");
    }

    private void UpdateStatusEffects() {
        _statusManager.Update(Time.deltaTime);
    }

    public bool TryApplyStatus(Character attacker, StatusEffectData data) {
        bool applied = _statusManager.TryApply(attacker, data);
        if (applied) {
            UpdateStatusEffectVisuals();
            OnStatusEffectApplied?.Invoke(data.type);
        }
        return applied;
    }

    public StatusEffectInstance GetStatus(StatusEffectType type) {
        return _statusManager.Get(type);
    }

    // 削除予約（ループ中に変化させないため）
    public void RequestRemoveStatus(StatusEffectInstance instance) {
        _statusManager.RequestRemoveStatus(instance);
    }

    public List<Character> GetCombatTargets(Character source) {
        return _combatSystems.GetEnemies(source);
    }

    // 行動可能か
    public bool CanAct() {
        foreach (var s in _statusManager.Effects) {
            if (s.Data.behaviour.ShouldBlockAction(this, s)) return false;
        }
        return true;
    }

    public float GetCurrentHPRatio() {
        return _currentHP / GetFinalStatus(StatusType.MaxHP);
    }

    public float GetCurrentMPRatio() {
        return _currentMP / GetFinalStatus(StatusType.MaxMP);
    }

    // MP の自然回復効果
    private void UpdateMPRegeneration() {
        float regen = GetFinalStatus(StatusType.MPRegen);
        if (regen <= 0f) return;

        float interval = 1f / regen;
        _regenTimer += Time.deltaTime;

        if (_regenTimer >= interval) {
            RecoverMP(1);
            _regenTimer -= interval;
        }

        OnMPChanged?.Invoke(_currentMP, MaxMP);
    }

    public void RecoverHP(int amount) {
        if (amount <= 0) return;

        _currentHP += amount;
        _currentHP = Mathf.Min(_currentHP, MaxHP);

        OnHPChanged?.Invoke(_currentHP, MaxHP);
    }

    public void RecoverMP(int amount) {
        if (amount <= 0) return;

        _currentMP += amount;
        _currentMP = Mathf.Min(_currentMP, MaxMP);

        OnMPChanged?.Invoke(_currentMP, MaxMP);
    }

    public bool TryConsumeMP(int amount) {
        if (_currentMP < amount) return false;
        _currentMP -= amount;
        Debug.Log($"{name} HP: {_currentMP}/{MaxMP}");

        OnMPChanged?.Invoke(_currentMP, MaxMP);
        if (amount > 0) Hooks.MPConsumed(amount);
        return true;
    }

    // ▭▬▭▬▭▬▭▬▭▬▭▬▭▬▭▬▭▬▭  DEBUG MODE  ▭▬▭▬▭▬▭▬▭▬▭▬▭▬▭▬▭▬▭

    [SerializeField] private List<GrowthItem> _startItems = new();
    
    public void Debug_PrintItems() {
        Debug.Log("xxx--- ITEM LIST ---xxx");
        foreach (var item in _itemInventory.Items) Debug.Log($"{item.ItemName} [{item.Rarity}]");
    }

    public void Debug_PrintStatus() {
        var statusLines = new List<string>();
        foreach (StatusType statusType in Enum.GetValues(typeof(StatusType))) {
            statusLines.Add($"{statusType}: {GetFinalStatus(statusType)}");
        }

        Debug.Log(
            $"xxx--- STATUS ---xxx\n" +
            $"HP: {_currentHP}/{MaxHP}\n" +
            $"MP: {_currentMP}/{MaxMP}\n" +
            string.Join("\n", statusLines));
    }
}