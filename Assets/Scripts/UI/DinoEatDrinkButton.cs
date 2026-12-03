using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using PixelSaur.Combat;

namespace PixelSaur.UI
{
    public enum EatDrinkButtonMode
    {
        Eat,
        Drink
    }

    /// <summary>
    /// 独立吃肉 / 喝水长按交互按钮（128x128 像素艺术风格）：
    /// - 受游戏控制设置 "独立喝水/吃肉按键" (SETTING_CTRL_STANDALONE_EAT_DRINK) 控制显隐；
    /// - 开启后：长按吃肉键进食附近猎物尸体，长按喝水键在水边/水域饮水；
    /// - 关闭后：自动隐藏并恢复长按攻击键进食/喝水。
    /// </summary>
    [ExecuteAlways]
    public class DinoEatDrinkButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [Header("功能模式")]
        [SerializeField] private EatDrinkButtonMode mode = EatDrinkButtonMode.Eat;

        [Header("按压与运行态反馈效果")]
        [SerializeField] private float pressScale = 0.92f;
        [SerializeField] private Color normalColor = Color.white;
        [SerializeField] private Color pressColor = new Color(0.76f, 0.76f, 0.76f, 1f);
        [SerializeField] private Color activeTapColor = new Color(1.0f, 0.94f, 0.55f, 1f);

        [Header("128x128 像素按钮贴图")]
        [SerializeField] private Sprite iconSprite;

        private Image _bgImage;
        private bool _isPointerDown;
        private Vector3 _originalScale = Vector3.one;

        public EatDrinkButtonMode Mode => mode;

        private void Awake()
        {
            EnsureAppearance();
        }

        private void Start()
        {
            if (Application.isPlaying)
            {
                bool enabledSetting = PlayerPrefs.GetInt(SubSettingsPageHUD.KeyStandaloneEatDrinkBtn, 0) == 1;
                gameObject.SetActive(enabledSetting);
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || _bgImage == null || _isPointerDown) return;

            bool isThisActionActive = false;
            var ctrl = DinoInteractionController.Instance;
            if (ctrl != null && ctrl.StandaloneEatDrinkMode && ctrl.StandaloneEatDrinkTapMode)
            {
                isThisActionActive = (mode == EatDrinkButtonMode.Eat && ctrl.CurrentInteraction == InteractionType.EatingPrey)
                    || (mode == EatDrinkButtonMode.Drink && ctrl.CurrentInteraction == InteractionType.DrinkingWater);
            }
            _bgImage.color = isThisActionActive ? activeTapColor : normalColor;
        }

        private void OnEnable()
        {
            EnsureAppearance();
        }

        private void OnDisable()
        {
            if (_isPointerDown)
            {
                ReleaseHold();
            }
        }

        private void OnValidate()
        {
            EnsureAppearance();
        }

        public void Configure(EatDrinkButtonMode buttonMode, Sprite sprite)
        {
            mode = buttonMode;
            if (sprite != null) iconSprite = sprite;
            EnsureAppearance();
        }

        public void EnsureAppearance()
        {
#if UNITY_EDITOR
            if (iconSprite == null)
            {
                string path = mode == EatDrinkButtonMode.Eat
                    ? "Assets/Textures/UI/btn_eat_128.png"
                    : "Assets/Textures/UI/btn_drink_128.png";
                iconSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
#endif
            _originalScale = Vector3.one;

            _bgImage = GetComponent<Image>();
            if (_bgImage == null) _bgImage = gameObject.AddComponent<Image>();
            if (iconSprite != null)
            {
                _bgImage.sprite = iconSprite;
            }
            _bgImage.type = Image.Type.Simple;
            _bgImage.preserveAspect = true;
            _bgImage.color = _isPointerDown ? pressColor : normalColor;
            _bgImage.raycastTarget = true;
        }

        public void ApplyCustomLayout(Vector2 anchoredPos, Vector2 size)
        {
            RectTransform rt = GetComponent<RectTransform>();
            if (rt == null) return;
            float dim = Mathf.Clamp(Mathf.Max(size.x, size.y), 90f, 320f);
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(dim, dim);
            EnsureAppearance();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _isPointerDown = true;
            transform.localScale = _originalScale * pressScale;
            if (_bgImage != null) _bgImage.color = pressColor;

            var ctrl = DinoInteractionController.Instance;
            if (ctrl != null)
            {
                if (ctrl.StandaloneEatDrinkTapMode)
                {
                    // 单击触发模式：点一次开始持续进食/喝水，再次点击停止
                    if (mode == EatDrinkButtonMode.Eat)
                        ctrl.TriggerStandaloneEatTap();
                    else
                        ctrl.TriggerStandaloneDrinkTap();
                }
                else
                {
                    // 长按触发模式：按住触发，松手打断
                    if (mode == EatDrinkButtonMode.Eat)
                        ctrl.SetEatButtonPressed(true);
                    else
                        ctrl.SetDrinkButtonPressed(true);
                }
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            ReleaseHold(interruptTap: false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_isPointerDown)
            {
                ReleaseHold(interruptTap: false);
            }
        }

        private void ReleaseHold(bool interruptTap = true)
        {
            _isPointerDown = false;
            transform.localScale = _originalScale;
            if (_bgImage != null) _bgImage.color = normalColor;

            var ctrl = DinoInteractionController.Instance;
            if (ctrl != null)
            {
                if (!ctrl.StandaloneEatDrinkTapMode || interruptTap)
                {
                    if (mode == EatDrinkButtonMode.Eat)
                        ctrl.SetEatButtonPressed(false);
                    else
                        ctrl.SetDrinkButtonPressed(false);
                }
            }
        }

        public static void RefreshAllVisibility(bool standaloneEnabled)
        {
            var buttons = FindObjectsByType<DinoEatDrinkButton>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                if (!standaloneEnabled)
                {
                    buttons[i].ReleaseHold();
                }
                buttons[i].gameObject.SetActive(standaloneEnabled);
            }
        }
    }
}
