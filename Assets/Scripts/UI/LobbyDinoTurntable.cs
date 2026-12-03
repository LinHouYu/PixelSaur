using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PixelSaur.UI
{
    /// <summary>
    /// 开始大厅 3D 恐龙模型 360° 自由旋转控制器：
    /// 支持 PC 端鼠标左键拖拽与 Android 手机端单指左右滑动旋转恐龙展示模型，带丝滑惯性阻尼；
    /// 自动过滤 UI 按钮区域与模态弹窗打开状态，绝不与按钮点击冲突。
    /// </summary>
    public class LobbyDinoTurntable : MonoBehaviour
    {
        [Header("旋转手感参数")]
        [Tooltip("横向拖动旋转灵敏度（度/像素）")]
        [Range(0.1f, 1.5f)]
        [SerializeField] private float dragSensitivity = 0.42f;

        [Tooltip("松手后的惯性阻尼衰减速度")]
        [Range(1f, 20f)]
        [SerializeField] private float inertiaDamping = 6.5f;

        [Tooltip("是否反向旋转")]
        [SerializeField] private bool invertDirection = false;

        private bool _isDragging;
        private int _activeTouchId = -1;
        private float _lastPointerX;
        private float _angularVelocity;

        public bool IsDragging => _isDragging;

        public void RotateByDeltaPixels(float deltaX)
        {
            float dir = invertDirection ? 1f : -1f;
            float deltaYaw = deltaX * dragSensitivity * dir;
            transform.Rotate(0f, deltaYaw, 0f, Space.World);
            float dt = Mathf.Max(0.008f, Time.unscaledDeltaTime);
            _angularVelocity = deltaYaw / dt;
        }

        private void Update()
        {
            if (IsBlockedByModal())
            {
                _isDragging = false;
                _activeTouchId = -1;
                _angularVelocity = 0f;
                return;
            }

            HandlePointerInput();

            if (!_isDragging && Mathf.Abs(_angularVelocity) > 0.5f)
            {
                float dt = Time.unscaledDeltaTime;
                transform.Rotate(0f, _angularVelocity * dt, 0f, Space.World);
                _angularVelocity = Mathf.Lerp(_angularVelocity, 0f, 1f - Mathf.Exp(-inertiaDamping * dt));
            }
        }

        private bool IsBlockedByModal()
        {
            if (UIPanelManager.Instance != null && UIPanelManager.Instance.OpenModalCount > 0) return true;
            if (SettingsMenuPanelHUD.Instance != null && SettingsMenuPanelHUD.Instance.IsOpen) return true;
            if (HudLayoutEditorHUD.Instance != null && HudLayoutEditorHUD.Instance.IsOpen) return true;
            return false;
        }

        private static bool IsPointerOverUI(Vector2 screenPos, int pointerId)
        {
            if (EventSystem.current == null) return false;
            if (pointerId >= 0 && EventSystem.current.IsPointerOverGameObject(pointerId)) return true;
            if (pointerId < 0 && EventSystem.current.IsPointerOverGameObject()) return true;

            // 兜底射线检测，确保新 InputSystem 下移动端触摸也能准确过滤 UI
            PointerEventData ped = new PointerEventData(EventSystem.current) { position = screenPos };
            var results = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, results);
            return results.Count > 0;
        }

        private void HandlePointerInput()
        {
#if ENABLE_INPUT_SYSTEM
            // 1. 优先处理移动端触屏单指拖拽
            Touchscreen ts = Touchscreen.current;
            if (ts != null)
            {
                if (_isDragging && _activeTouchId >= 0)
                {
                    bool found = false;
                    foreach (var touch in ts.touches)
                    {
                        if (touch.touchId.ReadValue() != _activeTouchId) continue;
                        found = true;
                        var phase = touch.phase.ReadValue();
                        if (phase == UnityEngine.InputSystem.TouchPhase.Moved || phase == UnityEngine.InputSystem.TouchPhase.Stationary)
                        {
                            float curX = touch.position.ReadValue().x;
                            RotateByDeltaPixels(curX - _lastPointerX);
                            _lastPointerX = curX;
                        }
                        else if (phase == UnityEngine.InputSystem.TouchPhase.Ended || phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                        {
                            _isDragging = false;
                            _activeTouchId = -1;
                        }
                        break;
                    }
                    if (!found)
                    {
                        _isDragging = false;
                        _activeTouchId = -1;
                    }
                    return;
                }
                else if (!_isDragging)
                {
                    foreach (var touch in ts.touches)
                    {
                        if (touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Began)
                        {
                            Vector2 pos = touch.position.ReadValue();
                            int id = touch.touchId.ReadValue();
                            if (!IsPointerOverUI(pos, id))
                            {
                                _isDragging = true;
                                _activeTouchId = id;
                                _lastPointerX = pos.x;
                                _angularVelocity = 0f;
                                return;
                            }
                        }
                    }
                }
            }

            // 2. PC 端鼠标左键拖拽
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 mPos = mouse.position.ReadValue();
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (!IsPointerOverUI(mPos, -1))
                    {
                        _isDragging = true;
                        _activeTouchId = -1;
                        _lastPointerX = mPos.x;
                        _angularVelocity = 0f;
                    }
                }
                else if (_isDragging && _activeTouchId == -1)
                {
                    if (mouse.leftButton.isPressed)
                    {
                        RotateByDeltaPixels(mPos.x - _lastPointerX);
                        _lastPointerX = mPos.x;
                    }
                    else
                    {
                        _isDragging = false;
                    }
                }
            }
#else
            if (Input.touchCount > 0)
            {
                Touch t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began && !IsPointerOverUI(t.position, t.fingerId))
                {
                    _isDragging = true;
                    _activeTouchId = t.fingerId;
                    _lastPointerX = t.position.x;
                    _angularVelocity = 0f;
                }
                else if (_isDragging && t.fingerId == _activeTouchId)
                {
                    if (t.phase == TouchPhase.Moved)
                    {
                        RotateByDeltaPixels(t.position.x - _lastPointerX);
                        _lastPointerX = t.position.x;
                    }
                    else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                    {
                        _isDragging = false;
                        _activeTouchId = -1;
                    }
                }
            }
            else if (Input.GetMouseButtonDown(0))
            {
                if (!IsPointerOverUI(Input.mousePosition, -1))
                {
                    _isDragging = true;
                    _activeTouchId = -1;
                    _lastPointerX = Input.mousePosition.x;
                    _angularVelocity = 0f;
                }
            }
            else if (_isDragging && _activeTouchId == -1)
            {
                if (Input.GetMouseButton(0))
                {
                    RotateByDeltaPixels(Input.mousePosition.x - _lastPointerX);
                    _lastPointerX = Input.mousePosition.x;
                }
                else
                {
                    _isDragging = false;
                }
            }
#endif
        }
    }
}
