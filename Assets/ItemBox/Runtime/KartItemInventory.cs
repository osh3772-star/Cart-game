using System;
using System.Collections.Generic;
using KartUnity.Audio;
using KartUnity.Courses;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KartUnity.ItemBoxes
{
    /// <summary>
    /// Snapshot passed via <see cref="KartItemInventory.OnRouletteStarted"/> so the HUD can animate
    /// without coupling to inventory internals.
    /// </summary>
    public readonly struct ItemRouletteStartInfo
    {
        public readonly bool RollingMain;
        public readonly bool RollingSub;
        public readonly float Duration;
        public readonly IReadOnlyList<ItemData> Pool;

        public ItemRouletteStartInfo(bool rollingMain, bool rollingSub, float duration, IReadOnlyList<ItemData> pool)
        {
            RollingMain = rollingMain;
            RollingSub = rollingSub;
            Duration = duration;
            Pool = pool;
        }
    }

    /// <summary>
    /// Event-driven 2-slot kart item inventory (MainSlot + SubSlot) with weighted roulette,
    /// Mario-Kart-style early confirm on item key press, unscaled-time pause safety,
    /// and optional bridge into Cart-game's Course03Drive & KartAudio.
    /// </summary>
    [DisallowMultipleComponent]
    public class KartItemInventory : MonoBehaviour
    {
        [Header("Item Pool")]
        [Tooltip("Weighted item pool. If empty, loads Resources/ItemBox/Items or creates 4 Chiikawa test items.")]
        [SerializeField] private List<ItemData> itemPool = new List<ItemData>();

        [Header("Roulette Settings")]
        [Tooltip("Roulette spin duration in unscaled seconds.")]
        [Min(0.25f)]
        [SerializeField] private float rouletteDuration = 1.4f;

        [Tooltip("Minimum elapsed time before the player can fast-confirm the roulette with the item key.")]
        [Min(0f)]
        [SerializeField] private float earlyConfirmMinDelay = 0.22f;

        [Header("Input & Cart-game Integration")]
        [Tooltip("Automatically poll item use / early-confirm key input on this kart.")]
        [SerializeField] private bool handleLocalInput = true;

        [Tooltip("When attached to a Course03Drive kart, trigger its mapped item effect on use.")]
        [SerializeField] private bool bridgeToCourse03Drive = true;

        [Header("Audio Overrides (Optional - defaults to KartAudioCatalog)")]
        [SerializeField] private AudioClip confirmSfxOverride;
        [SerializeField] private AudioClip useSfxOverride;

        /// <summary>Fired when one or both slots begin rolling.</summary>
        public event Action<ItemRouletteStartInfo> OnRouletteStarted;

        /// <summary>Fired when a slot's roulette finishes (slotIndex: 0 = MainSlot, 1 = SubSlot).</summary>
        public event Action<int, ItemData> OnItemDecided;

        /// <summary>Fired when the main item is used (usedItem, promotedNewMainSlot).</summary>
        public event Action<ItemData, ItemData> OnItemUsed;

        /// <summary>Fired whenever MainSlot or SubSlot changes.</summary>
        public event Action<ItemData, ItemData> OnSlotsChanged;

        public ItemData MainSlot { get; private set; }
        public ItemData SubSlot { get; private set; }

        public bool IsMainRouletteActive => _mainRolling;
        public bool IsSubRouletteActive => _subRolling;
        public bool IsRouletteActive => _mainRolling || _subRolling;
        public float RouletteDuration => rouletteDuration;
        public float MainRouletteProgress => _mainRolling ? Mathf.Clamp01(_mainElapsed / Mathf.Max(0.01f, rouletteDuration)) : 0f;
        public float SubRouletteProgress => _subRolling ? Mathf.Clamp01(_subElapsed / Mathf.Max(0.01f, rouletteDuration)) : 0f;
        public IReadOnlyList<ItemData> ItemPool
        {
            get
            {
                EnsureItemPool();
                return itemPool;
            }
        }

        private Course03Drive _drive;
        private bool _mainRolling;
        private bool _subRolling;
        private float _mainElapsed;
        private float _subElapsed;
        private ItemData _pendingMain;
        private ItemData _pendingSub;
        private ItemData _lastGrantedItem;
        private bool _itemKeyWasHeld;
        private bool _poolInitialized;

        private void Awake()
        {
            _drive = GetComponent<Course03Drive>();
            EnsureItemPool();
        }

        private void Update()
        {
            float unscaledDt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            // Advance active roulettes using unscaled time so pause menus never corrupt state.
            if (_mainRolling)
            {
                _mainElapsed += unscaledDt;
                if (_mainElapsed >= rouletteDuration)
                {
                    FinalizeMainSlot();
                }
            }

            if (_subRolling)
            {
                _subElapsed += unscaledDt;
                if (_subElapsed >= rouletteDuration)
                {
                    FinalizeSubSlot();
                }
            }

            if (handleLocalInput && IsLocalHumanKart())
            {
                PollItemInput();
            }
        }

        /// <summary>
        /// Triggers the item roulette for 1 (normal box) or up to 2 (double box) empty slots.
        /// Returns true if at least one slot started rolling.
        /// </summary>
        public bool TryTriggerRoulette(int itemCount)
        {
            if (itemCount <= 0) return false;
            EnsureItemPool();
            if (itemPool.Count == 0) return false;

            int remaining = Mathf.Clamp(itemCount, 1, 2);
            bool startedMain = false;
            bool startedSub = false;

            if (remaining > 0 && MainSlot == null && !_mainRolling)
            {
                _mainRolling = true;
                _mainElapsed = 0f;
                _pendingMain = RollWeightedItem();
                startedMain = true;
                remaining--;
            }

            if (remaining > 0 && SubSlot == null && !_subRolling)
            {
                _subRolling = true;
                _subElapsed = 0f;
                _pendingSub = RollWeightedItem(_pendingMain);
                startedSub = true;
            }

            if (!startedMain && !startedSub)
            {
                return false;
            }

            OnRouletteStarted?.Invoke(new ItemRouletteStartInfo(
                startedMain,
                startedSub,
                rouletteDuration,
                itemPool));

            return true;
        }

        /// <summary>
        /// If a roulette is currently spinning, fast-confirms it (Mario Kart style);
        /// otherwise uses the item held in MainSlot.
        /// </summary>
        public bool TryUseOrFastConfirm()
        {
            if (IsRouletteActive)
            {
                return TryFastConfirmRoulette();
            }
            return UseMainItem();
        }

        /// <summary>
        /// Immediately locks any active roulette that has passed <see cref="earlyConfirmMinDelay"/>.
        /// </summary>
        public bool TryFastConfirmRoulette()
        {
            bool confirmedAny = false;

            if (_mainRolling && _mainElapsed >= earlyConfirmMinDelay)
            {
                FinalizeMainSlot();
                confirmedAny = true;
            }

            if (_subRolling && _subElapsed >= earlyConfirmMinDelay)
            {
                FinalizeSubSlot();
                confirmedAny = true;
            }

            return confirmedAny;
        }

        /// <summary>
        /// Uses MainSlot if ready, bridges optional Course03Drive effect, and shifts SubSlot into MainSlot.
        /// </summary>
        public bool UseMainItem()
        {
            if (_mainRolling || MainSlot == null)
            {
                return false;
            }

            ItemData used = MainSlot;
            MainSlot = null;

            // Shift reserve item (or active sub-slot roll) into MainSlot
            if (SubSlot != null)
            {
                MainSlot = SubSlot;
                SubSlot = null;
            }
            else if (_subRolling)
            {
                _mainRolling = true;
                _mainElapsed = _subElapsed;
                _pendingMain = _pendingSub;
                _subRolling = false;
                _subElapsed = 0f;
                _pendingSub = null;
            }

            ExecuteItemEffect(used);
            OnItemUsed?.Invoke(used, MainSlot);
            OnSlotsChanged?.Invoke(MainSlot, SubSlot);
            return true;
        }

        /// <summary>
        /// Clears both slots and cancels any active roulette (e.g. on race reset).
        /// </summary>
        public void ClearInventory()
        {
            _mainRolling = false;
            _subRolling = false;
            _mainElapsed = 0f;
            _subElapsed = 0f;
            _pendingMain = null;
            _pendingSub = null;
            _lastGrantedItem = null;
            MainSlot = null;
            SubSlot = null;
            OnSlotsChanged?.Invoke(null, null);
        }

        /// <summary>
        /// Replaces the weighted item pool at runtime or from an editor setup script.
        /// </summary>
        public void SetItemPool(IEnumerable<ItemData> items)
        {
            itemPool.Clear();
            if (items != null)
            {
                foreach (var item in items)
                {
                    if (item != null) itemPool.Add(item);
                }
            }
            _poolInitialized = itemPool.Count > 0;
        }

        private void FinalizeMainSlot()
        {
            _mainRolling = false;
            _mainElapsed = 0f;
            ItemData decided = _pendingMain != null ? _pendingMain : RollWeightedItem();
            _pendingMain = null;
            MainSlot = decided;

            PlayConfirmAudio();
            OnItemDecided?.Invoke(0, decided);
            OnSlotsChanged?.Invoke(MainSlot, SubSlot);
        }

        private void FinalizeSubSlot()
        {
            _subRolling = false;
            _subElapsed = 0f;
            ItemData decided = _pendingSub != null ? _pendingSub : RollWeightedItem();
            _pendingSub = null;

            // If MainSlot opened up before Sub finished rolling, promote directly into MainSlot
            if (MainSlot == null && !_mainRolling)
            {
                MainSlot = decided;
                PlayConfirmAudio();
                OnItemDecided?.Invoke(0, decided);
            }
            else
            {
                SubSlot = decided;
                PlayConfirmAudio();
                OnItemDecided?.Invoke(1, decided);
            }

            OnSlotsChanged?.Invoke(MainSlot, SubSlot);
        }

        private float CandidateWeight(ItemData candidate)
        {
            if (candidate == null) return 0f;
            if (_drive != null && candidate.mappedCourseItem != Course03Item.None)
                return Mathf.Max(0f, Course03Items.Weight(candidate.mappedCourseItem, Course03Items.BandIndex(_drive.LeaderGapPercent)));
            return Mathf.Max(0f, candidate.weight);
        }

        private ItemData RollWeightedItem(ItemData exclude = null)
        {
            EnsureItemPool();
            if (itemPool.Count == 0) { _lastGrantedItem = null; return null; }

            ItemData effectiveExclude = exclude ?? _lastGrantedItem;
            float totalWeight = 0f;
            for (int i = 0; i < itemPool.Count; i++)
            {
                if (itemPool[i] != null && itemPool[i] != effectiveExclude)
                {
                    totalWeight += CandidateWeight(itemPool[i]);
                }
            }

            if (totalWeight <= 0f)
            {
                effectiveExclude = null;
                for (int i = 0; i < itemPool.Count; i++)
                {
                    if (itemPool[i] != null)
                    {
                        totalWeight += CandidateWeight(itemPool[i]);
                    }
                }
            }

            ItemData result;
            if (totalWeight <= 0f)
            {
                result = itemPool[UnityEngine.Random.Range(0, itemPool.Count)];
            }
            else
            {
                float roll = UnityEngine.Random.value * totalWeight;
                result = null;
                for (int i = 0; i < itemPool.Count; i++)
                {
                    var candidate = itemPool[i];
                    if (candidate == null || candidate == effectiveExclude) continue;
                    float w = CandidateWeight(candidate);
                    if (roll <= w) { result = candidate; break; }
                    roll -= w;
                }

                if (result == null)
                {
                    for (int i = 0; i < itemPool.Count; i++)
                    {
                        if (itemPool[i] != null && itemPool[i] != effectiveExclude) { result = itemPool[i]; break; }
                    }
                    if (result == null) result = itemPool[itemPool.Count - 1];
                }
            }

            if (result != null && result.mappedCourseItem == Course03Item.Rocket && Course03Items.RocketFielded())
            {
                bool dashExcluded = effectiveExclude != null && effectiveExclude.mappedCourseItem == Course03Item.Dash;
                if (!dashExcluded)
                {
                    for (int i = 0; i < itemPool.Count; i++)
                    {
                        if (itemPool[i] != null && itemPool[i] != effectiveExclude && itemPool[i].mappedCourseItem == Course03Item.Dash) { result = itemPool[i]; break; }
                    }
                }
                else
                {
                    // Dash is the excluded previous grant: use the same first-non-excluded
                    // fallback as above, skipping Rocket while one is fielded.
                    for (int i = 0; i < itemPool.Count; i++)
                    {
                        if (itemPool[i] != null && itemPool[i] != effectiveExclude && itemPool[i].mappedCourseItem != Course03Item.Rocket) { result = itemPool[i]; break; }
                    }
                }
            }

            _lastGrantedItem = result;
            return result;
        }

        private void ExecuteItemEffect(ItemData used)
        {
            if (used == null) return;

            if (bridgeToCourse03Drive && _drive != null && used.mappedCourseItem != Course03Item.None)
            {
                _drive.GiveItem(used.mappedCourseItem);
                _drive.UseItem();
                if (_drive.humanInput)
                {
                    _drive.Flash(used.displayName + "!", used.accentColor, 1.0f);
                }
                return;
            }

            AudioClip clip = useSfxOverride != null ? useSfxOverride : KartAudio.Clips != null ? KartAudio.Clips.boostMini : null;
            if (clip != null)
            {
                if (KartAudio.Enabled) KartAudio.PlaySfx(clip, 0.88f, 1.0f, 0.04f);
                else AudioSource.PlayClipAtPoint(clip, transform.position, 0.85f);
            }
        }

        private void PlayConfirmAudio()
        {
            if (!IsLocalHumanKart()) return;

            AudioClip clip = confirmSfxOverride != null
                ? confirmSfxOverride
                : KartAudio.Clips != null ? KartAudio.Clips.itemRouletteDone : null;

            if (clip != null)
            {
                if (KartAudio.Enabled) KartAudio.PlaySfx(clip, 0.88f, 1.0f, 0.02f, cooldown: 0.12f);
                else AudioSource.PlayClipAtPoint(clip, transform.position, 0.85f);
            }
        }

        private bool IsLocalHumanKart()
        {
            return _drive == null || _drive.humanInput;
        }

        private void PollItemInput()
        {
            bool pressedNow = false;

            if (_drive != null)
            {
                var slotInput = Course03Controls.ReadLocal(_drive.keys);
                pressedNow = slotInput.item;
            }
            else
            {
#if ENABLE_INPUT_SYSTEM
                var kb = Keyboard.current;
                if (kb != null)
                {
                    pressedNow = kb.eKey.isPressed || kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
                }
                var pad = Gamepad.current;
                if (pad != null && pad.leftShoulder.isPressed)
                {
                    pressedNow = true;
                }
#elif ENABLE_LEGACY_INPUT_MANAGER
                pressedNow = Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
#endif
            }

            if (pressedNow && !_itemKeyWasHeld)
            {
                TryUseOrFastConfirm();
            }

            _itemKeyWasHeld = pressedNow;
        }

        private void EnsureItemPool()
        {
            if (_poolInitialized && itemPool.Count > 0) return;

            // Strip nulls if partially assigned in Inspector
            for (int i = itemPool.Count - 1; i >= 0; i--)
            {
                if (itemPool[i] == null) itemPool.RemoveAt(i);
            }

            if (itemPool.Count == 0)
            {
                var loaded = Resources.LoadAll<ItemData>("ItemBox/Items");
                if (loaded != null && loaded.Length > 0)
                {
                    itemPool.AddRange(loaded);
                }
            }

            if (itemPool.Count == 0)
            {
                itemPool.Add(ItemData.CreateRuntimeInstance(
                    "star_candy_boost",
                    KartUnity.Game.GameLoc.T("별사탕 부스트", "こんぺいとうブースト"),
                    35f,
                    new Color(1.00f, 0.88f, 0.45f, 1f),
                    Course03Item.Dash,
                    KartUnity.Game.GameLoc.T("달콤한 별사탕을 먹고 순간 가속합니다!", "甘いこんぺいとうを食べて瞬間加速します！")));

                itemPool.Add(ItemData.CreateRuntimeInstance(
                    "pudding_trap",
                    KartUnity.Game.GameLoc.T("길가 푸딩 함정", "道端プリントラップ"),
                    30f,
                    new Color(0.99f, 0.82f, 0.42f, 1f),
                    Course03Item.Honey,
                    KartUnity.Game.GameLoc.T("뒤쪽 트랙에 말랑한 푸딩 함정을 떨어뜨립니다.", "後方のコースにぷるぷるプリンの罠を落とします。")));

                itemPool.Add(ItemData.CreateRuntimeInstance(
                    "sasumata_shot",
                    KartUnity.Game.GameLoc.T("사스마타 샷", "さすまたショット"),
                    25f,
                    new Color(0.95f, 0.72f, 0.82f, 1f),
                    Course03Item.Balloon,
                    KartUnity.Game.GameLoc.T("앞선 라이벌을 향해 사스마타를 날립니다!", "前方のライバルに向けてさすまたを飛ばします！")));

                itemPool.Add(ItemData.CreateRuntimeInstance(
                    "shooting_star_invincible",
                    KartUnity.Game.GameLoc.T("별똥별 무적", "流れ星無敵"),
                    10f,
                    new Color(1.00f, 0.78f, 0.36f, 1f),
                    Course03Item.Rocket,
                    KartUnity.Game.GameLoc.T("반짝이는 별똥별이 되어 무적 질주를 펼칩니다!", "輝く流れ星になって無敵の疾走を繰り広げます！")));
            }

            _poolInitialized = true;
        }
    }
}
