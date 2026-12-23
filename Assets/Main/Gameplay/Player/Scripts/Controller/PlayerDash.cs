using UnityEngine;

/// <summary>
/// 冲刺（纯 Root Motion 驱动，代码不推位移）。
///
/// Animator 约定（在 Attack 层第 1 层上搭）：
///   Empty ──DashTrigger──► Dash ──Exit Time = 1──► Empty
///
/// 动画剪辑 Inspector → Animation 页签：
///   Root Transform Position (XZ) 不勾 Bake Into Pose，位移才会由动画输出。
/// </summary>
public class PlayerDash : MonoBehaviour
{
    [Tooltip("冲刺时间（秒），比动画略短一点，避免结尾拖沓")]
    [SerializeField] private float dashDuration = 0.55f;

    [Tooltip("冲刺结束后的冷却（秒）")]
    [SerializeField] private float cooldown = 0.4f;

    private static readonly int DashTriggerHash = Animator.StringToHash("DashTrigger");

    private Animator _animator;
    private CharacterController _controller;
    private float _timer;        // 本次冲刺剩余时间
    private float _cooldownTimer;

    public bool IsDashing => _timer > 0f;

    void Awake()
    {
        _animator = GetComponentInChildren<Animator>();
        _controller = GetComponent<CharacterController>();
    }

    /// <summary>尝试起手冲刺：冷却中、空中、已在冲刺时忽略</summary>
    public void TryDash()
    {
        if (_animator == null) return;
        if (IsDashing || _cooldownTimer > 0f) return;
        if (_controller != null && !_controller.isGrounded) return;

        _timer = dashDuration;
        _animator.SetTrigger(DashTriggerHash);
    }

    public void UpdateDash()
    {
        if (_cooldownTimer > 0f) _cooldownTimer -= Time.deltaTime;

        if (_timer <= 0f) return;

        _timer -= Time.deltaTime;
        if (_timer <= 0f) _cooldownTimer = cooldown;
    }
}
