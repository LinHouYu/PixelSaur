using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PixelSaur.UI
{
    /// <summary>
    /// 开始场景大厅主控制器：
    /// 管理左上货币栏（化石币 / 琥珀）+ 账号等级 + 好友系统、右侧 5 按钮主动作面板（含恐龙训练）、
    /// 左下可收起杂项工具抽屉（设置 / 公告 / 图鉴 / 布局编辑），以及 3D 恐龙展示与子弹窗层级管理。
    /// </summary>
    public class StartMenuController : MonoBehaviour
    {
        public const string GameSceneName = "Game";

        [Header("交互按钮绑定")]
        [SerializeField] private Button startGameButton;
        [SerializeField] private Button gearSettingsButton;
        [SerializeField] private Button profileButton;
        [SerializeField] private Button goldAddButton;
        [SerializeField] private Button amberAddButton;
        [SerializeField] private Button codexButton;
        [SerializeField] private Button noticeButton;
        [SerializeField] private Button questButton;
        [SerializeField] private Button inventoryButton;
        [SerializeField] private Button shopButton;
        [SerializeField] private Button trainingButton;
        [SerializeField] private Button hudLayoutButton;
        [SerializeField] private Button friendsButton;
        [SerializeField] private Text friendsButtonLabel;

        [Header("左下角可收纳杂项抽屉")]
        [SerializeField] private RectTransform miscDrawerRect;
        [SerializeField] private Button miscDrawerToggleButton;
        [SerializeField] private Text miscDrawerToggleText;
        [SerializeField] private GameObject miscDrawerItemsGroup;
        [SerializeField] private float miscDrawerCollapsedWidth = 108f;
        [SerializeField] private float miscDrawerExpandedWidth = 568f;
        [SerializeField] private float miscDrawerAnimDuration = 0.22f;

        [Header("货币文本引用")]
        [SerializeField] private Text goldAmountText;
        [SerializeField] private Text amberAmountText;

        [Header("任务、公告、背包、商店、好友与占位弹窗面板")]
        [SerializeField] private QuestPanelHUD questPanel;
        [SerializeField] private NoticePanelHUD noticePanel;
        [SerializeField] private InventoryPanelHUD inventoryPanel;
        [SerializeField] private ShopPanelHUD shopPanel;
        [SerializeField] private FriendPanelHUD friendPanel;
        [SerializeField] private GameObject infoModalPanel;
        [SerializeField] private Text infoModalTitle;
        [SerializeField] private Text infoModalBody;
        [SerializeField] private Button infoModalCloseButton;

        [Header("同步设置菜单引用")]
        [SerializeField] private SettingsMenuPanelHUD settingsMenuPanel;

        private bool _isMiscDrawerExpanded;
        private Coroutine _drawerAnimCoroutine;

        public bool IsMiscDrawerExpanded => _isMiscDrawerExpanded;

        private void Awake()
        {
            SubSettingsPageHUD.ApplyAllSavedSettingsAtStartup();
            UISoundManager.ApplySavedAudioVolumes();
            QuestManager.EnsureInitialized();
            InventoryManager.EnsureInitialized();
            ShopManager.EnsureInitialized();
            FriendManager.EnsureInitialized();
            InventoryPanelHUD.SyncLobbyDinoPreview();
        }

        private void OnEnable()
        {
            BindListeners();
            RegisterManagedPanels();
            QuestManager.OnDataChanged += RefreshCurrencyLabels;
            InventoryManager.OnInventoryChanged += InventoryPanelHUD.SyncLobbyDinoPreview;
            FriendManager.OnFriendsChanged += RefreshFriendBadge;
            RefreshCurrencyLabels();
            RefreshFriendBadge();
            InventoryPanelHUD.SyncLobbyDinoPreview();
            SetMiscDrawerState(false, immediate: true);
        }

        private void OnDisable()
        {
            UnbindListeners();
            QuestManager.OnDataChanged -= RefreshCurrencyLabels;
            InventoryManager.OnInventoryChanged -= InventoryPanelHUD.SyncLobbyDinoPreview;
            FriendManager.OnFriendsChanged -= RefreshFriendBadge;
        }

        private void RegisterManagedPanels()
        {
            if (UIPanelManager.Instance == null) return;
            if (infoModalPanel != null)
            {
                UIPanelManager.Instance.RegisterPanel("InfoModal", infoModalPanel, useModalDimmer: true);
            }
            if (questPanel != null)
            {
                UIPanelManager.Instance.RegisterPanel("QuestPanel", questPanel.gameObject, useModalDimmer: true);
            }
            if (noticePanel != null)
            {
                UIPanelManager.Instance.RegisterPanel("NoticePanel", noticePanel.gameObject, useModalDimmer: true);
            }
            if (inventoryPanel != null)
            {
                UIPanelManager.Instance.RegisterPanel("InventoryPanel", inventoryPanel.gameObject, useModalDimmer: true);
            }
            if (shopPanel != null)
            {
                UIPanelManager.Instance.RegisterPanel("ShopPanel", shopPanel.gameObject, useModalDimmer: true);
            }
            if (friendPanel != null)
            {
                UIPanelManager.Instance.RegisterPanel("FriendPanel", friendPanel.gameObject, useModalDimmer: true);
            }
        }

        private void RefreshCurrencyLabels()
        {
            if (goldAmountText != null) goldAmountText.text = QuestManager.Gold.ToString("N0");
            if (amberAmountText != null) amberAmountText.text = QuestManager.Amber.ToString("N0");
        }

        private void RefreshFriendBadge()
        {
            if (friendsButtonLabel == null) return;
            int pending = FriendManager.GetPendingRequestCount();
            friendsButtonLabel.text = pending > 0 ? $"查找好友 ({pending})" : "查找好友";
        }

        private void BindListeners()
        {
            if (startGameButton != null)
            {
                startGameButton.onClick.RemoveListener(HandleStartGame);
                startGameButton.onClick.AddListener(HandleStartGame);
            }
            if (gearSettingsButton != null)
            {
                gearSettingsButton.onClick.RemoveListener(HandleOpenSettings);
                gearSettingsButton.onClick.AddListener(HandleOpenSettings);
            }
            if (profileButton != null)
            {
                profileButton.onClick.RemoveListener(HandleOpenProfile);
                profileButton.onClick.AddListener(HandleOpenProfile);
            }
            if (goldAddButton != null)
            {
                goldAddButton.onClick.RemoveListener(HandleOpenShop);
                goldAddButton.onClick.AddListener(HandleOpenShop);
            }
            if (amberAddButton != null)
            {
                amberAddButton.onClick.RemoveListener(HandleOpenAmberRecharge);
                amberAddButton.onClick.AddListener(HandleOpenAmberRecharge);
            }
            if (codexButton != null)
            {
                codexButton.onClick.RemoveListener(HandleOpenCodex);
                codexButton.onClick.AddListener(HandleOpenCodex);
            }
            if (noticeButton != null)
            {
                noticeButton.onClick.RemoveListener(HandleOpenNotice);
                noticeButton.onClick.AddListener(HandleOpenNotice);
            }
            if (questButton != null)
            {
                questButton.onClick.RemoveListener(HandleOpenQuests);
                questButton.onClick.AddListener(HandleOpenQuests);
            }
            if (inventoryButton != null)
            {
                inventoryButton.onClick.RemoveListener(HandleOpenInventory);
                inventoryButton.onClick.AddListener(HandleOpenInventory);
            }
            if (shopButton != null)
            {
                shopButton.onClick.RemoveListener(HandleOpenShop);
                shopButton.onClick.AddListener(HandleOpenShop);
            }
            if (trainingButton != null)
            {
                trainingButton.onClick.RemoveListener(HandleOpenTraining);
                trainingButton.onClick.AddListener(HandleOpenTraining);
            }
            if (hudLayoutButton != null)
            {
                hudLayoutButton.onClick.RemoveListener(HandleOpenHudLayoutEditor);
                hudLayoutButton.onClick.AddListener(HandleOpenHudLayoutEditor);
            }
            if (miscDrawerToggleButton != null)
            {
                miscDrawerToggleButton.onClick.RemoveListener(ToggleMiscDrawer);
                miscDrawerToggleButton.onClick.AddListener(ToggleMiscDrawer);
            }
            if (friendsButton != null)
            {
                friendsButton.onClick.RemoveListener(HandleOpenFriends);
                friendsButton.onClick.AddListener(HandleOpenFriends);
            }
            if (infoModalCloseButton != null)
            {
                infoModalCloseButton.onClick.RemoveListener(HandleCloseInfoModal);
                infoModalCloseButton.onClick.AddListener(HandleCloseInfoModal);
            }
        }

        private void UnbindListeners()
        {
            if (startGameButton != null) startGameButton.onClick.RemoveListener(HandleStartGame);
            if (gearSettingsButton != null) gearSettingsButton.onClick.RemoveListener(HandleOpenSettings);
            if (profileButton != null) profileButton.onClick.RemoveListener(HandleOpenProfile);
            if (goldAddButton != null) goldAddButton.onClick.RemoveListener(HandleOpenShop);
            if (amberAddButton != null) amberAddButton.onClick.RemoveListener(HandleOpenAmberRecharge);
            if (codexButton != null) codexButton.onClick.RemoveListener(HandleOpenCodex);
            if (noticeButton != null) noticeButton.onClick.RemoveListener(HandleOpenNotice);
            if (questButton != null) questButton.onClick.RemoveListener(HandleOpenQuests);
            if (inventoryButton != null) inventoryButton.onClick.RemoveListener(HandleOpenInventory);
            if (shopButton != null) shopButton.onClick.RemoveListener(HandleOpenShop);
            if (trainingButton != null) trainingButton.onClick.RemoveListener(HandleOpenTraining);
            if (hudLayoutButton != null) hudLayoutButton.onClick.RemoveListener(HandleOpenHudLayoutEditor);
            if (miscDrawerToggleButton != null) miscDrawerToggleButton.onClick.RemoveListener(ToggleMiscDrawer);
            if (friendsButton != null) friendsButton.onClick.RemoveListener(HandleOpenFriends);
            if (infoModalCloseButton != null) infoModalCloseButton.onClick.RemoveListener(HandleCloseInfoModal);
        }

        private void HandleStartGame()
        {
            UISoundManager.PlaySave();
            UIPanelManager.Instance?.CloseAllPanels();
            SceneTransitionLoader.LoadSceneWithTransition(GameSceneName, "正在加载 3D 恐龙岛屿场景...");
        }

        private void HandleOpenSettings()
        {
            if (settingsMenuPanel == null)
            {
                var found = Resources.FindObjectsOfTypeAll<SettingsMenuPanelHUD>();
                if (found.Length > 0) settingsMenuPanel = found[0];
            }
            if (settingsMenuPanel != null)
            {
                settingsMenuPanel.ToggleMenu();
            }
        }

        private void HandleOpenQuests()
        {
            if (questPanel != null)
            {
                questPanel.OpenDefault();
            }
        }

        private void HandleOpenInventory()
        {
            if (inventoryPanel != null)
            {
                inventoryPanel.OpenDefault();
            }
        }

        private void HandleOpenShop()
        {
            if (shopPanel != null)
            {
                shopPanel.OpenDefault();
            }
            else
            {
                HandleOpenCurrencyHint();
            }
        }

        private void HandleOpenFriends()
        {
            if (friendPanel != null)
            {
                friendPanel.OpenDefault();
            }
        }

        private void HandleOpenAmberRecharge()
        {
            if (shopPanel != null)
            {
                shopPanel.OpenRechargeTab();
            }
            else
            {
                HandleOpenCurrencyHint();
            }
        }

        private void HandleOpenProfile()
        {
            ShowInfoModal("驯龙者档案 (占位)", "当前角色：霸王龙 (T-Rex)\n生存等级：Lv.1\n说明：此处为顶部头像状态栏占位弹窗，可接入账号与恐龙成长数据。");
        }

        private void HandleOpenCurrencyHint()
        {
            ShowInfoModal("资源货币栏", $"化石币：{QuestManager.Gold:N0}\n琥珀：{QuestManager.Amber:N0}\n说明：可在【恐龙商店】一次性购买恐龙与皮肤并自动写入游戏仓库，也可点击【充值测试】补充货币。");
        }

        private void HandleOpenTraining()
        {
            ShowInfoModal("恐龙训练 (UP)", "当前角色：霸王龙 (T-Rex)\n训练项目：攻击力强化 / 移动敏捷 / 生存耐力（即将开放）\n提示：进入 3D 岛屿进食猎物即可体验 4 阶段恐龙进化与 3.5 倍完全体成长！");
        }

        private void HandleOpenHudLayoutEditor()
        {
            HudLayoutEditorHUD.OpenGlobalEditor();
        }

        public void ToggleMiscDrawer()
        {
            UISoundManager.PlayClick();
            SetMiscDrawerState(!_isMiscDrawerExpanded, immediate: false);
        }

        public void SetMiscDrawerState(bool expanded, bool immediate)
        {
            _isMiscDrawerExpanded = expanded;
            if (miscDrawerToggleText != null)
            {
                miscDrawerToggleText.text = expanded ? "◀" : "设置 ▶";
            }

            if (miscDrawerRect == null)
            {
                if (miscDrawerItemsGroup != null) miscDrawerItemsGroup.SetActive(expanded);
                return;
            }

            float targetW = expanded ? miscDrawerExpandedWidth : miscDrawerCollapsedWidth;
            if (immediate || !Application.isPlaying)
            {
                if (_drawerAnimCoroutine != null)
                {
                    StopCoroutine(_drawerAnimCoroutine);
                    _drawerAnimCoroutine = null;
                }
                miscDrawerRect.sizeDelta = new Vector2(targetW, miscDrawerRect.sizeDelta.y);
                if (miscDrawerItemsGroup != null) miscDrawerItemsGroup.SetActive(expanded);
                return;
            }

            if (_drawerAnimCoroutine != null) StopCoroutine(_drawerAnimCoroutine);
            _drawerAnimCoroutine = StartCoroutine(AnimateMiscDrawerRoutine(expanded, targetW));
        }

        private IEnumerator AnimateMiscDrawerRoutine(bool expanded, float targetW)
        {
            if (expanded && miscDrawerItemsGroup != null)
            {
                miscDrawerItemsGroup.SetActive(true);
            }

            float startW = miscDrawerRect.sizeDelta.x;
            float h = miscDrawerRect.sizeDelta.y;
            float dur = Mathf.Max(0.08f, miscDrawerAnimDuration);
            float t = 0f;

            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                miscDrawerRect.sizeDelta = new Vector2(Mathf.Lerp(startW, targetW, ease), h);
                yield return null;
            }

            miscDrawerRect.sizeDelta = new Vector2(targetW, h);
            if (!expanded && miscDrawerItemsGroup != null)
            {
                miscDrawerItemsGroup.SetActive(false);
            }
            _drawerAnimCoroutine = null;
        }

        private void HandleOpenCodex()
        {
            ShowInfoModal("恐龙图鉴 (占位)", "• 霸王龙 (T-Rex)：强力陆地掠食者，拥有撕咬、潜行、狂暴冲刺与震慑吼叫技能。\n• 绿色猎物 / 红色危险生物：岛屿生态测试体。");
        }

        private void HandleOpenNotice()
        {
            if (noticePanel != null)
            {
                noticePanel.OpenPanel();
            }
            else
            {
                ShowInfoModal("岛屿生存公告", "• 在此处齿轮设置修改的画质、帧率、草地密度、音量与镜头灵敏度均会自动保存，进入 3D 岛屿后立即同步生效！");
            }
        }

        private void ShowInfoModal(string title, string body)
        {
            if (infoModalTitle != null) infoModalTitle.text = title;
            if (infoModalBody != null) infoModalBody.text = body;
            UIPanelManager.Instance?.OpenPanel("InfoModal");
        }

        private void HandleCloseInfoModal()
        {
            UIPanelManager.Instance?.ClosePanel("InfoModal");
        }
    }
}
