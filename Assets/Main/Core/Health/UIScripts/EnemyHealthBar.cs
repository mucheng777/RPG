using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 敌人头顶血条的显示控制：始终面朝相机、超距离隐藏、受伤后才显示。
/// 挂在 HealthBarCanvas 预制体根物体上（该物体已挂 HealthBarUI）。
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class EnemyHealthBar : MonoBehaviour
{
    [Header("显示规则")]
    [SerializeField] private bool showOnlyWhenDamaged = true;  // 只在受伤后显示
    [SerializeField] private float autoHideDelay = 3f;         // 受伤后显示多久（秒）
    [SerializeField] private float visibleDistance = 12f;      // 超过这个距离隐藏

    private IHealthSystem _health;
    private CanvasGroup _group;
    private Camera _cam;
    private float _timer;

    void Awake()
    {
        _health = GetComponentInParent<IHealthSystem>();
        _group = GetComponent<CanvasGroup>();
        _group.alpha = 0f;

        // 同物体上的 HealthBarUI 只负责填充条，显隐交给本脚本，避免两个脚本抢 alpha
        var bar = GetComponent<HealthBarUI>();
        if (bar != null) bar.ControlVisibility = false;

        // 血条不接收鼠标射线，否则会挡住玩家的攻击点击
        foreach (var graphic in GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
    }

    void OnEnable()
    {
        if (_health != null) _health.OnHealthChanged += OnHealthChanged;
        _timer = 0f;
    }

    void OnDisable()
    {
        if (_health != null) _health.OnHealthChanged -= OnHealthChanged;
    }

    // 只有掉血才计时；满血（对象池重置时）不触发显示
    private void OnHealthChanged(float current, float max)
    {
        if (current < max) _timer = autoHideDelay;
    }

    void LateUpdate()
    {
        if (_cam == null) _cam = Camera.main;
        if (_cam == null) return;

        // 只跟随相机的水平朝向，不复制俯仰角，否则血条会跟着镜头往前倾
        transform.rotation = Quaternion.Euler(0f, _cam.transform.eulerAngles.y, 0f);

        if (_timer > 0f) _timer -= Time.deltaTime;

        bool alive = _health != null && _health.IsAlive;
        bool near = Vector3.SqrMagnitude(_cam.transform.position - transform.position)
                    <= visibleDistance * visibleDistance;
        bool turnedOn = !showOnlyWhenDamaged || _timer > 0f;

        SetVisible(alive && near && turnedOn);
    }

    // 只在状态变化时改 alpha，避免每帧触发 Canvas 重建
    private void SetVisible(bool visible)
    {
        float target = visible ? 1f : 0f;
        if (!Mathf.Approximately(_group.alpha, target)) _group.alpha = target;
    }
}
