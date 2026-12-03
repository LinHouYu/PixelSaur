using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace PixelSaur.UI
{
    /// <summary>
    /// 齿轮设置菜单面板组件：
    /// 1. 中间圆角 Panel 占比至少 60% 屏幕；
    /// 2. Panel 内部包含 4 个高辨识度亮色按钮（从上到下）：继续游戏、恐龙仓库、游戏设置、退出岛屿（红色，点击二次确认）；
    /// 3. 按钮保持原倒角药丸外观（ui_bevel_pill_64x64），通过明亮语义配色快速区分功能；
    /// 4. 动画效果：
    ///    - 打开：灰蒙蒙背景从下往上填充（Fill Vertical），中间 Panel 从小变大（Scale 0.2 -> 1.0）；
    ///    - 关闭：灰蒙蒙面板往下拉回到游戏（Slide Down Offscreen）。
    /// </summary>
    [ExecuteAlways]
    public class SettingsMenuPanelHUD : MonoBehaviour
    {
        public static SettingsMenuPanelHUD Instance { get; private set; }

        [Header("精灵资产")]
        [Tooltip("面板底层圆角切片底板精灵 (hud_pill_bg_64x64)")]
        [SerializeField] private Sprite roundedPillSprite;
        [Tooltip("按钮明亮倒角药丸精灵 (ui_bevel_pill_64x64，与大厅按钮保持统一形状但支持明亮色彩)")]
        [SerializeField] private Sprite buttonPillSprite;

        [Header("尺寸与比例 (占比至少 60% 屏幕)")]
        [Range(0.6f, 0.95f)]
        [SerializeField] private float panelWidthRatio = 0.68f;
        [Range(0.6f, 0.95f)]
        [SerializeField] private float panelHeightRatio = 0.80f;

        [Header("颜色配置（高辨识度亮色语义配色）")]
        [SerializeField] private Color foggyOverlayColor = new Color(0.16f, 0.20f, 0.26f, 0.72f);
        [SerializeField] private Color panelBgColor = new Color(0.55f, 0.62f, 0.72f, 0.96f);
        [SerializeField] private Color resumeBtnColor = new Color(0.24f, 0.96f, 0.46f, 1.0f);
        [SerializeField] private Color warehouseBtnColor = new Color(0.20f, 0.86f, 0.94f, 1.0f);
        [SerializeField] private Color gameSettingsBtnColor = new Color(0.28f, 0.68f, 1.00f, 1.0f);
        [SerializeField] private Color exitIslandBtnColor = new Color(0.98f, 0.28f, 0.28f, 1.0f);
        [SerializeField] private Color buttonBgColor = Color.white;
        [SerializeField] private Color buttonHoverColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        [SerializeField] private Color buttonPressedColor = new Color(0.84f, 0.90f, 1.0f, 1f);

        [Header("动画时长")]
        [SerializeField] private float openDuration = 0.35f;
        [SerializeField] private float closeDuration = 0.28f;

        [Header("按钮交互事件")]
        public UnityEvent onResumeClicked;
        public UnityEvent onWarehouseClicked;
        public UnityEvent onGraphicsSettingsClicked;
        public UnityEvent onControlsClicked;
        public UnityEvent onExitIslandConfirmed;

        [Header("节点与组件引用")]
        [SerializeField] private RectTransform rootRect;
        [SerializeField] private Image foggyBgImage;
        [SerializeField] private RectTransform centerPanelRect;
        [SerializeField] private Image centerPanelBg;
        [SerializeField] private CanvasGroup centerPanelCanvasGroup;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button warehouseButton;
        [SerializeField] private Button graphicsButton;
        [SerializeField] private Button controlsButton;

        private GameObject _exitConfirmModalObj;
        private Button _exitConfirmYesBtn;
        private Button _exitConfirmNoBtn;

        private Coroutine _animCoroutine;
        private bool _isOpen = false;

        public bool IsOpen => _isOpen;
        public bool IsExitConfirmOpen => _exitConfirmModalObj != null && _exitConfirmModalObj.activeSelf;

        private void Awake()
        {
            if (Application.isPlaying)
            {
                if (Instance == null) Instance = this;
                else if (Instance != this) { Destroy(gameObject); return; }
            }

            LoadDefaultSprites();
            EnsureUIHierarchy();
        }

        private void OnEnable()
        {
            LoadDefaultSprites();
            EnsureUIHierarchy();
            BindButtonListeners();
        }

        private void OnDisable()
        {
            UnbindButtonListeners();
        }

        private void LoadDefaultSprites()
        {
#if UNITY_EDITOR
            if (roundedPillSprite == null)
            {
                roundedPillSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Textures/UI/hud_pill_bg_64x64.png");
            }
            if (buttonPillSprite == null)
            {
                buttonPillSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Textures/UI/ui_bevel_pill_64x64.png");
            }
#endif
        }

        public void RestoreOriginalButtonColors()
        {
            panelHeightRatio = 0.80f;
            foggyOverlayColor = new Color(0.16f, 0.20f, 0.26f, 0.72f);
            panelBgColor = new Color(0.55f, 0.62f, 0.72f, 0.96f);
            resumeBtnColor = new Color(0.24f, 0.96f, 0.46f, 1.0f);
            warehouseBtnColor = new Color(0.20f, 0.86f, 0.94f, 1.0f);
            gameSettingsBtnColor = new Color(0.28f, 0.68f, 1.00f, 1.0f);
            exitIslandBtnColor = new Color(0.98f, 0.28f, 0.28f, 1.0f);
            buttonBgColor = Color.white;
            buttonHoverColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            buttonPressedColor = new Color(0.84f, 0.90f, 1.0f, 1f);
        }

        private static void SetLayerRecursively(Transform root, int layer)
        {
            if (root == null || layer < 0) return;
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++)
            {
                SetLayerRecursively(root.GetChild(i), layer);
            }
        }

        public void EnsureUIHierarchy()
        {
            // 自动升级旧场景中序列化残留的暗灰色按钮配色，确保按钮明亮清晰可一眼辨识
            if (resumeBtnColor.r > 0.50f || exitIslandBtnColor.r < 0.80f || gameSettingsBtnColor.b < 0.80f || panelBgColor.r < 0.45f)
            {
                RestoreOriginalButtonColors();
            }

            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0)
            {
                SetLayerRecursively(transform, uiLayer);
            }

            rootRect = GetComponent<RectTransform>();
            if (rootRect == null) rootRect = gameObject.AddComponent<RectTransform>();

            // 根节点：全屏拉伸
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            rootRect.pivot = new Vector2(0.5f, 0.5f);

            // 1. 灰蒙蒙背景 (从下往上填充 Image)
            Transform bgTr = transform.Find("FoggyBackground");
            GameObject bgObj = bgTr != null ? bgTr.gameObject : new GameObject("FoggyBackground", typeof(RectTransform), typeof(Image), typeof(Button));
            bgObj.transform.SetParent(transform, false);
            bgObj.transform.SetSiblingIndex(0);

            RectTransform bgRT = bgObj.GetComponent<RectTransform>();
            bgRT.anchorMin = Vector2.zero;
            bgRT.anchorMax = Vector2.one;
            bgRT.offsetMin = Vector2.zero;
            bgRT.offsetMax = Vector2.zero;

            foggyBgImage = bgObj.GetComponent<Image>();
            foggyBgImage.sprite = null;
            foggyBgImage.type = Image.Type.Simple;
            foggyBgImage.color = foggyOverlayColor;
            foggyBgImage.raycastTarget = true;
            SetFoggyFill(_isOpen ? 1f : 0f);

            // 点击背景也可顺畅关闭
            Button bgBtn = bgObj.GetComponent<Button>();
            bgBtn.targetGraphic = foggyBgImage;
            bgBtn.onClick.RemoveListener(CloseMenu);
            bgBtn.onClick.AddListener(CloseMenu);

            // 2. 中间圆角 Panel (占比至少 60% 屏幕)
            Transform panelTr = transform.Find("CenterPanel");
            GameObject panelObj = panelTr != null ? panelTr.gameObject : new GameObject("CenterPanel", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            panelObj.transform.SetParent(transform, false);
            panelObj.transform.SetSiblingIndex(1);

            centerPanelRect = panelObj.GetComponent<RectTransform>();
            float marginX = (1f - panelWidthRatio) * 0.5f;
            float marginY = (1f - panelHeightRatio) * 0.5f;
            centerPanelRect.anchorMin = new Vector2(marginX, marginY);
            centerPanelRect.anchorMax = new Vector2(1f - marginX, 1f - marginY);
            centerPanelRect.offsetMin = Vector2.zero;
            centerPanelRect.offsetMax = Vector2.zero;
            centerPanelRect.pivot = new Vector2(0.5f, 0.5f);

            centerPanelBg = panelObj.GetComponent<Image>();
            centerPanelBg.sprite = roundedPillSprite;
            centerPanelBg.type = Image.Type.Sliced;
            centerPanelBg.color = panelBgColor;
            centerPanelBg.raycastTarget = true;

            centerPanelCanvasGroup = panelObj.GetComponent<CanvasGroup>();

            Font mainFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (mainFont == null) mainFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            // 3. Panel 顶部标题 "游戏设置"
            Transform titleTr = panelTr.Find("TitleText");
            GameObject titleObj = titleTr != null ? titleTr.gameObject : new GameObject("TitleText", typeof(RectTransform), typeof(Text), typeof(Outline));
            titleObj.transform.SetParent(panelTr, false);

            RectTransform titleRT = titleObj.GetComponent<RectTransform>();
            titleRT.anchorMin = new Vector2(0f, 1f);
            titleRT.anchorMax = new Vector2(1f, 1f);
            titleRT.pivot = new Vector2(0.5f, 1f);
            titleRT.anchoredPosition = new Vector2(0f, -34f);
            titleRT.sizeDelta = new Vector2(0f, 64f);

            Text titleText = titleObj.GetComponent<Text>();
            titleText.font = mainFont;
            titleText.fontSize = 40;
            titleText.fontStyle = FontStyle.Bold;
            titleText.alignment = TextAnchor.MiddleCenter;
            titleText.color = new Color(0.92f, 0.95f, 1.0f, 1f);
            titleText.text = "游戏设置";
            titleText.raycastTarget = false;

            Outline titleOutline = titleObj.GetComponent<Outline>();
            titleOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            titleOutline.effectDistance = new Vector2(1.5f, -1.5f);

            // 分割线
            Transform divTr = panelTr.Find("Divider");
            GameObject divObj = divTr != null ? divTr.gameObject : new GameObject("Divider", typeof(RectTransform), typeof(Image));
            divObj.transform.SetParent(panelTr, false);
            RectTransform divRT = divObj.GetComponent<RectTransform>();
            divRT.anchorMin = new Vector2(0.1f, 1f);
            divRT.anchorMax = new Vector2(0.9f, 1f);
            divRT.pivot = new Vector2(0.5f, 1f);
            divRT.anchoredPosition = new Vector2(0f, -110f);
            divRT.sizeDelta = new Vector2(0f, 2f);
            Image divImg = divObj.GetComponent<Image>();
            divImg.color = new Color(0.40f, 0.46f, 0.58f, 0.45f);
            divImg.raycastTarget = false;

            // 4. 四个按钮的垂直布局容器（继续游戏 / 恐龙仓库 / 画面设置 / 游戏控制）
            Transform groupTr = panelTr.Find("ButtonGroup");
            GameObject groupObj = groupTr != null ? groupTr.gameObject : new GameObject("ButtonGroup", typeof(RectTransform), typeof(VerticalLayoutGroup));
            groupObj.transform.SetParent(panelTr, false);

            RectTransform groupRT = groupObj.GetComponent<RectTransform>();
            groupRT.anchorMin = new Vector2(0.5f, 0.5f);
            groupRT.anchorMax = new Vector2(0.5f, 0.5f);
            groupRT.pivot = new Vector2(0.5f, 0.5f);
            groupRT.anchoredPosition = new Vector2(0f, -42f);
            groupRT.sizeDelta = new Vector2(720f, 490f);

            VerticalLayoutGroup vlg = groupObj.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 22f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            // 按钮 1: 继续游戏（亮翠绿）
            resumeButton = EnsureMenuButton(groupObj.transform, "ResumeButton", "继续游戏", mainFont, resumeBtnColor);
            // 按钮 2: 恐龙仓库（亮青蓝）
            warehouseButton = EnsureMenuButton(groupObj.transform, "WarehouseButton", "恐龙仓库", mainFont, warehouseBtnColor);
            // 按钮 3: 游戏设置（合并画面设置与游戏控制双标签，亮天蓝）
            graphicsButton = EnsureMenuButton(groupObj.transform, "GraphicsButton", "游戏设置", mainFont, gameSettingsBtnColor);
            // 按钮 4: 退出岛屿（亮红色，点击二次确认返回主菜单）
            controlsButton = EnsureMenuButton(groupObj.transform, "ControlsButton", "退出岛屿", mainFont, exitIslandBtnColor);

            if (resumeButton != null) resumeButton.transform.SetSiblingIndex(0);
            if (warehouseButton != null) warehouseButton.transform.SetSiblingIndex(1);
            if (graphicsButton != null) graphicsButton.transform.SetSiblingIndex(2);
            if (controlsButton != null) controlsButton.transform.SetSiblingIndex(3);

            // 5. 退出岛屿二次确认弹窗（初始隐藏）
            EnsureExitConfirmModal(mainFont);

            if (!_isOpen)
            {
                if (centerPanelRect != null) centerPanelRect.localScale = Vector3.one;
                SetFoggyFill(0f);
                if (_exitConfirmModalObj != null) _exitConfirmModalObj.SetActive(false);
            }
        }

        private Button EnsureMenuButton(Transform parent, string name, string label, Font font, Color baseColor)
        {
            Transform btnTr = parent.Find(name);
            GameObject btnObj = btnTr != null ? btnTr.gameObject : new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);

            RectTransform btnRT = btnObj.GetComponent<RectTransform>();
            btnRT.sizeDelta = new Vector2(680f, 98f);

            Image img = btnObj.GetComponent<Image>();
            img.sprite = buttonPillSprite != null ? buttonPillSprite : roundedPillSprite;
            img.type = Image.Type.Sliced;
            img.color = baseColor;
            img.raycastTarget = true;

            Button btn = btnObj.GetComponent<Button>();
            btn.targetGraphic = img;

            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = buttonHoverColor;
            cb.pressedColor = buttonPressedColor;
            cb.selectedColor = Color.white;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.1f;
            btn.colors = cb;

            Transform txtTr = btnObj.transform.Find("Text");
            GameObject txtObj = txtTr != null ? txtTr.gameObject : new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
            txtObj.transform.SetParent(btnObj.transform, false);

            RectTransform txtRT = txtObj.GetComponent<RectTransform>();
            txtRT.anchorMin = Vector2.zero;
            txtRT.anchorMax = Vector2.one;
            txtRT.offsetMin = Vector2.zero;
            txtRT.offsetMax = Vector2.zero;

            Text txt = txtObj.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 34;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.text = label;
            txt.raycastTarget = false;

            Outline outline = txtObj.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.90f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            return btn;
        }

        private void BindButtonListeners()
        {
            if (resumeButton != null)
            {
                resumeButton.onClick.RemoveListener(HandleResumeClick);
                resumeButton.onClick.AddListener(HandleResumeClick);
            }
            if (warehouseButton != null)
            {
                warehouseButton.onClick.RemoveListener(HandleWarehouseClick);
                warehouseButton.onClick.AddListener(HandleWarehouseClick);
            }
            if (graphicsButton != null)
            {
                graphicsButton.onClick.RemoveListener(HandleGraphicsClick);
                graphicsButton.onClick.AddListener(HandleGraphicsClick);
            }
            if (controlsButton != null)
            {
                controlsButton.onClick.RemoveListener(HandleControlsClick);
                controlsButton.onClick.AddListener(HandleControlsClick);
            }
        }

        private void UnbindButtonListeners()
        {
            if (resumeButton != null) resumeButton.onClick.RemoveListener(HandleResumeClick);
            if (warehouseButton != null) warehouseButton.onClick.RemoveListener(HandleWarehouseClick);
            if (graphicsButton != null) graphicsButton.onClick.RemoveListener(HandleGraphicsClick);
            if (controlsButton != null) controlsButton.onClick.RemoveListener(HandleControlsClick);
        }

        private void HandleResumeClick()
        {
            Debug.Log("<color=#66CCFF>[SettingsMenuPanelHUD] 点击【继续游戏】，面板往下拉回到游戏。</color>");
            onResumeClicked?.Invoke();
            CloseMenu();
        }

        private void HandleWarehouseClick()
        {
            UISoundManager.PlayOpen();
            Debug.Log("<color=#66CCFF>[SettingsMenuPanelHUD] 点击【恐龙仓库】，打开仓库面板切换恐龙与皮肤。</color>");
            onWarehouseClicked?.Invoke();
            CloseMenu();
            InventoryPanelHUD.OpenGlobalWarehouse();
        }

        private void HandleGraphicsClick()
        {
            UISoundManager.PlayOpen();
            Debug.Log("<color=#66CCFF>[SettingsMenuPanelHUD] 点击【游戏设置】，打开画面设置 / 游戏控制双标签设置页。</color>");
            onGraphicsSettingsClicked?.Invoke();
            SubSettingsPageHUD.OpenPage(SettingsCategory.Graphics);
        }

        private void HandleControlsClick()
        {
            UISoundManager.PlayAlert();
            Debug.Log("<color=#FF6666>[SettingsMenuPanelHUD] 点击【退出岛屿】，弹出二次确认弹窗。</color>");
            onControlsClicked?.Invoke();
            ShowExitConfirmModal();
        }

        private void EnsureExitConfirmModal(Font font)
        {
            Transform modalTr = transform.Find("ExitIslandConfirmDialog");
            _exitConfirmModalObj = modalTr != null ? modalTr.gameObject : new GameObject("ExitIslandConfirmDialog", typeof(RectTransform), typeof(Image));
            _exitConfirmModalObj.transform.SetParent(transform, false);

            RectTransform modalRT = _exitConfirmModalObj.GetComponent<RectTransform>();
            modalRT.anchorMin = Vector2.zero;
            modalRT.anchorMax = Vector2.one;
            modalRT.offsetMin = Vector2.zero;
            modalRT.offsetMax = Vector2.zero;

            Image dimImg = _exitConfirmModalObj.GetComponent<Image>();
            dimImg.sprite = null;
            dimImg.color = new Color(0f, 0f, 0f, 0.80f);
            dimImg.raycastTarget = true;

            Transform cardTr = _exitConfirmModalObj.transform.Find("ConfirmCard");
            GameObject cardObj = cardTr != null ? cardTr.gameObject : new GameObject("ConfirmCard", typeof(RectTransform), typeof(Image));
            cardObj.transform.SetParent(_exitConfirmModalObj.transform, false);

            RectTransform cardRT = cardObj.GetComponent<RectTransform>();
            cardRT.anchorMin = new Vector2(0.5f, 0.5f);
            cardRT.anchorMax = new Vector2(0.5f, 0.5f);
            cardRT.pivot = new Vector2(0.5f, 0.5f);
            cardRT.anchoredPosition = Vector2.zero;
            cardRT.sizeDelta = new Vector2(660f, 320f);

            Image cardImg = cardObj.GetComponent<Image>();
            cardImg.sprite = buttonPillSprite != null ? buttonPillSprite : roundedPillSprite;
            cardImg.type = Image.Type.Sliced;
            cardImg.color = new Color(0.16f, 0.21f, 0.29f, 1.00f);
            cardImg.raycastTarget = true;

            Transform titleTr = cardObj.transform.Find("Title");
            GameObject titleObj = titleTr != null ? titleTr.gameObject : new GameObject("Title", typeof(RectTransform), typeof(Text), typeof(Outline));
            titleObj.transform.SetParent(cardObj.transform, false);
            RectTransform titRT = titleObj.GetComponent<RectTransform>();
            titRT.anchorMin = new Vector2(0f, 0.68f);
            titRT.anchorMax = new Vector2(1f, 0.95f);
            titRT.offsetMin = Vector2.zero;
            titRT.offsetMax = Vector2.zero;
            Text titTxt = titleObj.GetComponent<Text>();
            titTxt.font = font;
            titTxt.fontSize = 36;
            titTxt.fontStyle = FontStyle.Bold;
            titTxt.alignment = TextAnchor.MiddleCenter;
            titTxt.color = new Color(1.0f, 0.42f, 0.42f, 1f);
            titTxt.text = "退出岛屿";
            titTxt.raycastTarget = false;
            Outline titOut = titleObj.GetComponent<Outline>();
            titOut.effectColor = new Color(0f, 0f, 0f, 0.85f);
            titOut.effectDistance = new Vector2(1.5f, -1.5f);

            Transform msgTr = cardObj.transform.Find("Message");
            GameObject msgObj = msgTr != null ? msgTr.gameObject : new GameObject("Message", typeof(RectTransform), typeof(Text), typeof(Outline));
            msgObj.transform.SetParent(cardObj.transform, false);
            RectTransform msgRT = msgObj.GetComponent<RectTransform>();
            msgRT.anchorMin = new Vector2(0.08f, 0.36f);
            msgRT.anchorMax = new Vector2(0.92f, 0.68f);
            msgRT.offsetMin = Vector2.zero;
            msgRT.offsetMax = Vector2.zero;
            Text msgTxt = msgObj.GetComponent<Text>();
            msgTxt.font = font;
            msgTxt.fontSize = 30;
            msgTxt.fontStyle = FontStyle.Bold;
            msgTxt.alignment = TextAnchor.MiddleCenter;
            msgTxt.color = Color.white;
            msgTxt.text = "真的要退出吗？";
            msgTxt.raycastTarget = false;
            Outline msgOut = msgObj.GetComponent<Outline>();
            msgOut.effectColor = new Color(0f, 0f, 0f, 0.85f);
            msgOut.effectDistance = new Vector2(1.5f, -1.5f);

            _exitConfirmYesBtn = EnsureConfirmButton(cardObj.transform, "BtnConfirmYes", "是", font,
                new Color(0.98f, 0.28f, 0.28f, 1.0f), new Vector2(-145f, 34f), new Vector2(236f, 76f));
            _exitConfirmYesBtn.onClick.RemoveListener(HandleExitIslandConfirmYes);
            _exitConfirmYesBtn.onClick.AddListener(HandleExitIslandConfirmYes);

            _exitConfirmNoBtn = EnsureConfirmButton(cardObj.transform, "BtnConfirmNo", "否", font,
                new Color(0.28f, 0.68f, 1.00f, 1.0f), new Vector2(145f, 34f), new Vector2(236f, 76f));
            _exitConfirmNoBtn.onClick.RemoveListener(HandleExitIslandConfirmNo);
            _exitConfirmNoBtn.onClick.AddListener(HandleExitIslandConfirmNo);

            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) SetLayerRecursively(_exitConfirmModalObj.transform, uiLayer);
        }

        private Button EnsureConfirmButton(Transform parent, string name, string label, Font font, Color baseColor, Vector2 pos, Vector2 size)
        {
            Transform tr = parent.Find(name);
            GameObject obj = tr != null ? tr.gameObject : new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);

            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = obj.GetComponent<Image>();
            img.sprite = buttonPillSprite != null ? buttonPillSprite : roundedPillSprite;
            img.type = Image.Type.Sliced;
            img.color = baseColor;
            img.raycastTarget = true;

            Button btn = obj.GetComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = buttonHoverColor;
            cb.pressedColor = buttonPressedColor;
            cb.selectedColor = Color.white;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.1f;
            btn.colors = cb;

            Transform txtTr = obj.transform.Find("Text");
            GameObject txtObj = txtTr != null ? txtTr.gameObject : new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
            txtObj.transform.SetParent(obj.transform, false);
            RectTransform txtRT = txtObj.GetComponent<RectTransform>();
            txtRT.anchorMin = Vector2.zero;
            txtRT.anchorMax = Vector2.one;
            txtRT.offsetMin = Vector2.zero;
            txtRT.offsetMax = Vector2.zero;
            Text txt = txtObj.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 30;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.text = label;
            txt.raycastTarget = false;
            Outline outline = txtObj.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.90f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            return btn;
        }

        public void ShowExitConfirmModal()
        {
            if (_exitConfirmModalObj == null)
            {
                EnsureUIHierarchy();
            }
            if (_exitConfirmModalObj != null)
            {
                _exitConfirmModalObj.SetActive(true);
                _exitConfirmModalObj.transform.SetAsLastSibling();
            }
        }

        public void HideExitConfirmModal()
        {
            if (_exitConfirmModalObj != null)
            {
                _exitConfirmModalObj.SetActive(false);
            }
        }

        public void HandleExitIslandConfirmYes()
        {
            UISoundManager.PlayClick();
            HideExitConfirmModal();
            onExitIslandConfirmed?.Invoke();

            Time.timeScale = 1f;
            string currentScene = SceneManager.GetActiveScene().name;
            if (!string.Equals(currentScene, "StartMenu", System.StringComparison.OrdinalIgnoreCase))
            {
                Debug.Log("<color=#FF8844>[SettingsMenuPanelHUD] 玩家确认退出岛屿，正在返回主菜单 StartMenu...</color>");
                if (Application.isPlaying)
                {
                    SceneTransitionLoader.LoadSceneWithTransition("StartMenu", "正在返回主菜单...");
                }
            }
            else
            {
                Debug.Log("<color=#66CCFF>[SettingsMenuPanelHUD] 当前已在主菜单，关闭设置面板。</color>");
                CloseMenu();
            }
        }

        public void HandleExitIslandConfirmNo()
        {
            UISoundManager.PlayClick();
            HideExitConfirmModal();
        }

        /// <summary>
        /// 切换菜单显示/隐藏
        /// </summary>
        public void ToggleMenu()
        {
            if (_isOpen)
            {
                CloseMenu();
            }
            else
            {
                OpenMenu();
            }
        }

        /// <summary>
        /// 打开菜单：背景从下往上填充，Panel 从小变大弹性放大
        /// </summary>
        public void OpenMenu()
        {
            if (Instance == null) Instance = this;
            LoadDefaultSprites();
            EnsureUIHierarchy();
            BindButtonListeners();

            if (_animCoroutine != null) StopCoroutine(_animCoroutine);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            // 保持 TopBarStatusHUD 位于设置面板之上，避免左上角齿轮与 FPS 条被灰蒙蒙遮罩压暗
            if (transform.parent != null)
            {
                Transform topBar = transform.parent.Find("TopBarStatusHUD");
                if (topBar != null)
                {
                    topBar.SetAsLastSibling();
                }
            }
            if (Application.isPlaying)
            {
                UISoundManager.PlayOpen();
                _animCoroutine = StartCoroutine(AnimateOpen());
            }
            else
            {
                _isOpen = true;
                if (rootRect != null) rootRect.anchoredPosition = Vector2.zero;
                SetFoggyFill(1f);
                if (centerPanelRect != null) centerPanelRect.localScale = Vector3.one;
                if (centerPanelCanvasGroup != null) centerPanelCanvasGroup.alpha = 1f;
                TopBarStatusHUD.Instance?.SetGearActive(true);
            }
        }

        /// <summary>
        /// 关闭菜单：面板往下拉回到游戏
        /// </summary>
        public void CloseMenu()
        {
            HideExitConfirmModal();
            if (_animCoroutine != null) StopCoroutine(_animCoroutine);
            if (!gameObject.activeInHierarchy)
            {
                _isOpen = false;
                return;
            }
            if (Application.isPlaying)
            {
                UISoundManager.PlayClose();
                _animCoroutine = StartCoroutine(AnimateClose());
            }
            else
            {
                _isOpen = false;
                if (rootRect != null) rootRect.anchoredPosition = Vector2.zero;
                SetFoggyFill(0f);
                gameObject.SetActive(false);
                TopBarStatusHUD.Instance?.SetGearActive(false);
            }
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3) + c1 * Mathf.Pow(x - 1f, 2);
        }

        private static float EaseInCubic(float x)
        {
            return x * x * x;
        }

        private void SetFoggyFill(float t)
        {
            if (foggyBgImage != null)
            {
                RectTransform rt = foggyBgImage.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = new Vector2(1f, Mathf.Clamp01(t));
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
        }

        private IEnumerator AnimateOpen()
        {
            _isOpen = true;
            gameObject.SetActive(true);
            if (rootRect != null) rootRect.anchoredPosition = Vector2.zero;

            if (centerPanelCanvasGroup != null) centerPanelCanvasGroup.alpha = 0f;
            if (centerPanelRect != null) centerPanelRect.localScale = new Vector3(0.2f, 0.2f, 1f);
            SetFoggyFill(0f);

            TopBarStatusHUD.Instance?.SetGearActive(true);

            float elapsed = 0f;
            while (elapsed < openDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / openDuration);

                // 1. 灰蒙蒙背景从下往上填充 (无图片纯色遮罩拉伸)
                SetFoggyFill(Mathf.SmoothStep(0f, 1f, t));

                // 2. Panel 从小变大（带自然微弹性）
                if (centerPanelRect != null)
                {
                    float s = Mathf.LerpUnclamped(0.2f, 1.0f, EaseOutBack(t));
                    centerPanelRect.localScale = new Vector3(s, s, 1f);
                }

                if (centerPanelCanvasGroup != null)
                {
                    centerPanelCanvasGroup.alpha = Mathf.Clamp01(t * 3f);
                }

                yield return null;
            }

            SetFoggyFill(1f);
            if (centerPanelRect != null) centerPanelRect.localScale = Vector3.one;
            if (centerPanelCanvasGroup != null) centerPanelCanvasGroup.alpha = 1f;
            _animCoroutine = null;
        }

        private IEnumerator AnimateClose()
        {
            _isOpen = false;
            TopBarStatusHUD.Instance?.SetGearActive(false);

            float canvasHeight = 1080f;
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                RectTransform cRT = canvas.GetComponent<RectTransform>();
                if (cRT != null && cRT.rect.height > 0)
                {
                    canvasHeight = cRT.rect.height;
                }
            }
            float targetY = -canvasHeight - 150f;

            float elapsed = 0f;
            while (elapsed < closeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / closeDuration);
                float easeT = EaseInCubic(t);

                // 灰蒙蒙面板往下拉回到游戏
                if (rootRect != null)
                {
                    rootRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, targetY, easeT));
                }

                yield return null;
            }

            if (rootRect != null) rootRect.anchoredPosition = Vector2.zero;
            SetFoggyFill(0f);
            gameObject.SetActive(false);
            _animCoroutine = null;
        }
    }
}
