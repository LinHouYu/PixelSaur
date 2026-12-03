using UnityEngine;
using PixelSaur.Player;
using PixelSaur.UI;
using PixelSaur.Creatures;
using PixelSaur.Water;

namespace PixelSaur.Combat
{
    public enum InteractionType
    {
        None,
        DrinkingWater,
        EatingPrey
    }

    /// <summary>
    /// 恐龙进食与饮水交互控制器：
    /// 1. 停留在水边或猎物尸体攻击范围内 0.4 秒，自动触发饮水或进食；
    /// 2. 交互进行中锁定角色位移，任何移动或跳跃操作可立即打断；
    /// 3. 饮水：每 0.2 秒恢复 5 点口渴度，满 100 自动打断退出；
    /// 4. 进食：每 1.5 秒吃一口（最多 3 口），每口恢复 20 饱食度与 15 生命，饱食度满 100 自动打断；
    /// 5. 驱动 DinoAttackIndicator 实时变色（敌人红、饮水蓝、猎物黄）；
    /// 6. 全流程参数 Inspector 暴露，方便微调。
    /// </summary>
    public class DinoInteractionController : MonoBehaviour
    {
        [Header("触发与判定阈值")]
        [Tooltip("在攻击范围内停留多久后开始喝水或进食（秒）")]
        [SerializeField] private float triggerDelay = 0.4f;

        [Tooltip("水面绝对高度（参考 WaterSurface Y 轴）")]
        [SerializeField] private float waterLevelY = 0.038f;

        [Tooltip("涉水或贴近水面的判定高度阈值（米，旧版兼容字段）")]
        [SerializeField] private float waterContactTolerance = 0.45f;

        [Tooltip("脚底接触/涉水判定容差（米，基于 CharacterController.bounds.min.y，与恐龙进化体型缩放无关）")]
        [Range(0.005f, 0.25f)]
        [SerializeField] private float feetWaterTolerance = 0.025f;

        [Header("饮水速率配置")]
        [Tooltip("饮水恢复间隔（秒）")]
        [SerializeField] private float drinkInterval = 0.2f;

        [Tooltip("每次饮水恢复口渴度数值")]
        [SerializeField] private float drinkRecoveryAmount = 5.0f;

        [Header("交互状态 (只读观察)")]
        [SerializeField] private InteractionType currentInteraction = InteractionType.None;
        [SerializeField] private float stayTimer = 0f;
        [SerializeField] private float actionTimer = 0f;

        private PlayerController _playerController;
        private CharacterController _characterController;
        private DinoAttackIndicator _indicator;

        public static DinoInteractionController Instance { get; private set; }

        public InteractionType CurrentInteraction => currentInteraction;
        public bool IsInteracting => currentInteraction != InteractionType.None;
        public float CurrentActionDuration { get; private set; }
        public float CurrentActionElapsed => actionTimer;
        public float CurrentActionRemaining => Mathf.Max(0f, CurrentActionDuration - actionTimer);

        private bool _mobileButtonPressed = false;
        private bool _eatButtonPressed = false;
        private bool _drinkButtonPressed = false;
        private bool _eatTapLatched = false;
        private bool _drinkTapLatched = false;
        private float _holdTimer = 0f;

        private bool _standaloneEatDrinkMode;
        private bool _standaloneEatDrinkTapMode;

        /// <summary>
        /// 开启后使用独立吃肉/喝水按键交互，关闭后恢复长按攻击键交互
        /// </summary>
        public bool StandaloneEatDrinkMode
        {
            get => _standaloneEatDrinkMode;
            set
            {
                _standaloneEatDrinkMode = value;
                if (!_standaloneEatDrinkMode)
                {
                    _eatButtonPressed = false;
                    _drinkButtonPressed = false;
                    _eatTapLatched = false;
                    _drinkTapLatched = false;
                }
            }
        }

        /// <summary>
        /// 独立吃肉/喝水按键触发模式：true = 单击一次即持续触发（再点或移动打断）；false = 长按触发
        /// </summary>
        public bool StandaloneEatDrinkTapMode
        {
            get => _standaloneEatDrinkTapMode;
            set
            {
                _standaloneEatDrinkTapMode = value;
                if (!_standaloneEatDrinkTapMode)
                {
                    _eatTapLatched = false;
                    _drinkTapLatched = false;
                }
            }
        }

        public bool CanDrinkWater { get; private set; }
        public bool CanEatPrey { get; private set; }
        public bool CanInteract => CanEatPrey || CanDrinkWater;

        public void SetButtonPressed(bool pressed)
        {
            _mobileButtonPressed = pressed;
            if (!pressed && !StandaloneEatDrinkMode && currentInteraction != InteractionType.None)
            {
                InterruptInteraction("玩家按键松开，打断动作");
            }
        }

        public void SetEatButtonPressed(bool pressed)
        {
            _eatButtonPressed = pressed;
            if (!pressed && !StandaloneEatDrinkTapMode && currentInteraction == InteractionType.EatingPrey)
            {
                InterruptInteraction("独立吃肉按键松开，打断进食");
            }
        }

        public void SetDrinkButtonPressed(bool pressed)
        {
            _drinkButtonPressed = pressed;
            if (!pressed && !StandaloneEatDrinkTapMode && currentInteraction == InteractionType.DrinkingWater)
            {
                InterruptInteraction("独立喝水按键松开，打断饮水");
            }
        }

        /// <summary>
        /// 独立吃肉按键单击模式：点一次立即进入持续进食，再次点击取消进食
        /// </summary>
        public void TriggerStandaloneEatTap()
        {
            if (!StandaloneEatDrinkMode || !StandaloneEatDrinkTapMode) return;

            if (currentInteraction == InteractionType.EatingPrey)
            {
                InterruptInteraction("再次点击吃肉按键，停止进食");
                return;
            }

            if (currentInteraction != InteractionType.None)
            {
                InterruptInteraction("切换至进食动作");
            }

            if (CanEatPrey)
            {
                _drinkTapLatched = false;
                _eatTapLatched = true;
                _holdTimer = triggerDelay;
            }
        }

        /// <summary>
        /// 独立喝水按键单击模式：点一次立即进入持续喝水，再次点击取消喝水
        /// </summary>
        public void TriggerStandaloneDrinkTap()
        {
            if (!StandaloneEatDrinkMode || !StandaloneEatDrinkTapMode) return;

            if (currentInteraction == InteractionType.DrinkingWater)
            {
                InterruptInteraction("再次点击喝水按键，停止饮水");
                return;
            }

            if (currentInteraction != InteractionType.None)
            {
                InterruptInteraction("切换至饮水动作");
            }

            if (CanDrinkWater)
            {
                _eatTapLatched = false;
                _drinkTapLatched = true;
                _holdTimer = triggerDelay;
            }
        }

        private void Awake()
        {
            Instance = this;
            _playerController = GetComponent<PlayerController>();
            _characterController = GetComponent<CharacterController>();
            _indicator = GetComponentInChildren<DinoAttackIndicator>();
            _standaloneEatDrinkMode = PlayerPrefs.GetInt(SubSettingsPageHUD.KeyStandaloneEatDrinkBtn, 0) == 1;
            _standaloneEatDrinkTapMode = PlayerPrefs.GetInt(SubSettingsPageHUD.KeyStandaloneEatDrinkTapMode, 0) == 1;

            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            if (Screen.orientation == ScreenOrientation.Portrait || Screen.orientation == ScreenOrientation.PortraitUpsideDown)
            {
                Screen.orientation = ScreenOrientation.LandscapeLeft;
            }
        }

        private void Update()
        {
            if (_playerController == null) _playerController = GetComponent<PlayerController>();
            if (_characterController == null) _characterController = GetComponent<CharacterController>();
            if (_indicator == null) _indicator = GetComponentInChildren<DinoAttackIndicator>();

            DetectSurroundingsAndUpdateIndicator();
            HandleInteractionLogic();
        }

        /// <summary>
        /// 获取恐龙真实脚底世界 Y 坐标（在 1.0x / 1.5x / 2.2x / 3.5x 所有进化体型下保持一致）
        /// </summary>
        private float GetPlayerFeetY()
        {
            if (_characterController != null)
            {
                return _characterController.bounds.min.y;
            }
            return transform.position.y - Mathf.Abs(transform.lossyScale.y);
        }

        /// <summary>
        /// 基于真实脚底高度判定是否涉水/处于可饮水水域（修复进化长大后因中心高度抬升导致无法喝水的 BUG）
        /// </summary>
        public bool IsPlayerInDrinkableWater()
        {
            float effectiveWaterY = WaterRippleManager.Instance != null
                ? WaterRippleManager.Instance.WaterLevel
                : waterLevelY;
            return GetPlayerFeetY() <= effectiveWaterY + feetWaterTolerance;
        }

        private Vector3 GetInteractionCenter()
        {
            // 以脚底上方 0.65m 作为球心，避免完全体 3.5x 角色中心离地过高导致够不到地面猎物尸体
            return new Vector3(transform.position.x, GetPlayerFeetY() + 0.65f, transform.position.z);
        }

        private float GetScaledInteractionRadius(float baseRadius)
        {
            float scaleMult = DinoEvolutionController.Instance != null
                ? Mathf.Max(1f, DinoEvolutionController.Instance.CurrentScaleMultiplier)
                : 1f;
            return baseRadius * (1f + (scaleMult - 1f) * 0.45f);
        }

        private void DetectSurroundingsAndUpdateIndicator()
        {
            if (_indicator == null) return;

            float radius = GetScaledInteractionRadius(_indicator.AttackRadius);
            Vector3 center = GetInteractionCenter();

            Collider[] hits = Physics.OverlapSphere(center, radius);

            GreenPreyCapsule closestPrey = null;
            RedHazardCapsule closestHazard = null;
            float closestDist = float.MaxValue;

            foreach (var hit in hits)
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;

                var prey = hit.GetComponentInParent<GreenPreyCapsule>();
                if (prey != null)
                {
                    prey.SetInAttackRange(true);
                    float d = Vector3.Distance(center, prey.transform.position);
                    if (d < closestDist)
                    {
                        closestDist = d;
                        closestPrey = prey;
                    }
                }

                var hazard = hit.GetComponentInParent<RedHazardCapsule>();
                if (hazard != null)
                {
                    hazard.SetInAttackRange(true);
                    closestHazard = hazard;
                }
            }

            // 基于脚底真实高度检测是否近水/涉水（适配全部进化阶段）
            bool isNearWater = IsPlayerInDrinkableWater();

            // 变色优先级：
            // 1. 存活敌人/猎物 -> 红色
            // 2. 死亡可吃猎物 -> 黄色
            // 3. 附近有水 -> 蓝色
            // 4. 移动中 -> 正常移动指示
            // 5. 静止 -> 隐藏
            bool isMoving = PlayerInputProxy.Instance != null && PlayerInputProxy.Instance.MoveInput.sqrMagnitude > 0.01f;

            if (closestHazard != null || (closestPrey != null && !closestPrey.IsDead))
            {
                _indicator.SetIndicatorState(IndicatorState.AttackEnemy); // 红色
            }
            else if (closestPrey != null && closestPrey.IsDead && closestPrey.RemainingFeedCount > 0)
            {
                _indicator.SetIndicatorState(IndicatorState.FeedCorpse); // 黄色
            }
            else if (isNearWater)
            {
                _indicator.SetIndicatorState(IndicatorState.DrinkWater); // 蓝色
            }
            else if (isMoving)
            {
                _indicator.SetIndicatorState(IndicatorState.NormalMove);
            }
            else
            {
                _indicator.SetIndicatorState(IndicatorState.IdleHidden);
            }
        }

        private void HandleInteractionLogic()
        {
            // 1. 若玩家拖动摇杆主动位移，或者按下跳跃，立即打断退出任何交互
            if (PlayerInputProxy.Instance != null && (PlayerInputProxy.Instance.MoveInput.sqrMagnitude > 0.05f || PlayerInputProxy.Instance.JumpRequested))
            {
                InterruptInteraction("玩家移动输入，打断动作");
                return;
            }

            // 2. 检测当前可交互的目标
            float baseRadius = _indicator != null ? _indicator.AttackRadius : 1.85f;
            float radius = GetScaledInteractionRadius(baseRadius);
            Vector3 center = GetInteractionCenter();

            GreenPreyCapsule ediblePrey = null;
            Collider[] hits = Physics.OverlapSphere(center, radius);
            foreach (var hit in hits)
            {
                var prey = hit.GetComponentInParent<GreenPreyCapsule>();
                if (prey != null && prey.IsDead && prey.RemainingFeedCount > 0)
                {
                    ediblePrey = prey;
                    break;
                }
            }

            bool isNearWater = IsPlayerInDrinkableWater();
            // 解除饱食度满 100 时无法进食的限制：只要附近有可食用猎物即可继续进食获取进化成长值
            CanEatPrey = ediblePrey != null;
            CanDrinkWater = isNearWater && (PlayerStatusUI.Instance == null || PlayerStatusUI.Instance.Thirst < 100f);

            // 3. 判定触发状态 (独立按键支持长按或单击模式；默认模式检测长按攻击键；PC 支持 J/E)
            bool pcHold = false;
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null)
            {
                pcHold = UnityEngine.InputSystem.Keyboard.current.jKey.isPressed || UnityEngine.InputSystem.Keyboard.current.eKey.isPressed;
            }
#else
            pcHold = Input.GetKey(KeyCode.J) || Input.GetKey(KeyCode.E);
#endif
            if (!CanEatPrey) _eatTapLatched = false;
            if (!CanDrinkWater) _drinkTapLatched = false;

            bool wantsEat = StandaloneEatDrinkMode
                ? (StandaloneEatDrinkTapMode ? (_eatTapLatched || pcHold) : (_eatButtonPressed || pcHold))
                : (_mobileButtonPressed || pcHold);
            bool wantsDrink = StandaloneEatDrinkMode
                ? (StandaloneEatDrinkTapMode ? (_drinkTapLatched || pcHold) : (_drinkButtonPressed || pcHold))
                : (_mobileButtonPressed || pcHold);

            bool canStartEat = wantsEat && CanEatPrey;
            bool canStartDrink = wantsDrink && CanDrinkWater;
            bool instantTapStart = StandaloneEatDrinkMode && StandaloneEatDrinkTapMode
                && ((_eatTapLatched && CanEatPrey) || (_drinkTapLatched && CanDrinkWater));

            // 4. 尚未进入交互时：长按模式需满 0.4 秒，独立按键单击模式点一下立即触发
            if (currentInteraction == InteractionType.None)
            {
                if (canStartEat || canStartDrink)
                {
                    _holdTimer += Time.deltaTime;
                    if (instantTapStart || _holdTimer >= triggerDelay)
                    {
                        if (canStartEat)
                        {
                            StartInteraction(InteractionType.EatingPrey, ediblePrey != null ? ediblePrey.FeedBiteDuration : 5.0f);
                        }
                        else if (canStartDrink)
                        {
                            StartInteraction(InteractionType.DrinkingWater, drinkInterval);
                        }
                    }
                }
                else
                {
                    _holdTimer = 0f;
                }
            }
            // 5. 正在交互中：对应按键松开立即打断，或数值回满自动打断
            else
            {
                bool stillHoldingCurrent = currentInteraction == InteractionType.EatingPrey ? wantsEat : wantsDrink;
                if (!stillHoldingCurrent)
                {
                    InterruptInteraction("按键松开，动作打断");
                    return;
                }

                if (currentInteraction == InteractionType.DrinkingWater)
                {
                    if (!isNearWater || (PlayerStatusUI.Instance != null && PlayerStatusUI.Instance.Thirst >= 100f))
                    {
                        InterruptInteraction("口渴已满或脱离水域，自动完成喝水");
                        return;
                    }

                    actionTimer += Time.deltaTime;
                    CurrentActionDuration = drinkInterval;
                    if (actionTimer >= drinkInterval)
                    {
                        actionTimer = 0f;
                        PlayerStatusUI.Instance?.ModifyThirst(drinkRecoveryAmount);
                        PixelSaur.UI.QuestManager.ReportProgress("drink", 1);
                        Debug.Log($"<color=#33CCFF>[DinoInteraction] 长按喝水中... 恢复 {drinkRecoveryAmount} 点水量。</color>");
                    }
                }
                else if (currentInteraction == InteractionType.EatingPrey)
                {
                    // 饱食度满 100 仍允许继续进食猎物直至猎物被吃完
                    if (ediblePrey == null || ediblePrey.RemainingFeedCount <= 0)
                    {
                        InterruptInteraction("猎物已吃完，自动完成进食");
                        return;
                    }

                    actionTimer += Time.deltaTime;
                    CurrentActionDuration = ediblePrey.FeedBiteDuration;
                    if (actionTimer >= ediblePrey.FeedBiteDuration)
                    {
                        actionTimer = 0f;
                        bool success = ediblePrey.BiteFeed();
                        if (!success)
                        {
                            InterruptInteraction("进食结束");
                        }
                    }
                }
            }
        }

        private void StartInteraction(InteractionType type, float initialDuration)
        {
            currentInteraction = type;
            actionTimer = 0f;
            stayTimer = 0f;
            CurrentActionDuration = Mathf.Max(0.01f, initialDuration);

            // 进食/喝水时不可以移动！
            if (_playerController != null)
            {
                _playerController.MovementLocked = true;
            }

            PixelSaur.Player.DinoAnimatorController.Instance?.BeginInteraction(type);
            Debug.Log($"<color=#FFFF33>[DinoInteraction] 开始执行动作: {type}，角色位移已锁定。</color>");
        }

        public void InterruptInteraction(string reason)
        {
            _eatTapLatched = false;
            _drinkTapLatched = false;
            _holdTimer = 0f;

            if (currentInteraction != InteractionType.None)
            {
                InteractionType endedType = currentInteraction;
                currentInteraction = InteractionType.None;
                actionTimer = 0f;
                stayTimer = 0f;
                CurrentActionDuration = 0f;

                if (_playerController != null)
                {
                    _playerController.MovementLocked = false;
                }

                PixelSaur.Player.DinoAnimatorController.Instance?.EndInteraction(endedType);
                Debug.Log($"[DinoInteraction] 退出动作 ({reason})，角色位移已解锁。");
            }
        }
    }
}
