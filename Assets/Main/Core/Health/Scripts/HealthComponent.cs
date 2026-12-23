using System;
using UnityEngine;

/// <summary>
/// 生命值数据管理组件（玩家/敌人通用基础组件）。
/// 同时实现两个职责分离的接口：
///   IHealthSystem —— 查血 + 听血条变化 + 加血（UI/技能系统使用）
///   IDamageable   —— 受伤入口（攻击系统使用）
///
/// 设计要点：
///   1. 单一受伤入口：所有伤害必须走 TakeDamage(DamageInfo)，
///      外部无法直接写 CurrentHealth，保证扣血必经计算/校验/事件链路。
///   2. 事件驱动观察者：血量变化 → OnHealthChanged，UI 自动刷新，逻辑层不引用任何 UI。
///   3. 边界条件：伤害合法性校验、血量钳制 [0, MaxHealth]、死亡锁（只死一次）。
///   4. 开闭原则：ModifyIncomingDamage / HandleDeath 为 protected virtual，
///      子类（PlayerHealth 无敌帧、EnemyHealth 死亡动画、护盾组件）直接扩展，不改本类。
/// </summary>
//尽管HealthComponent在哪里也没挂载，但是他的子类挂载上了，子类有父类的所有东西，所以就成了父类已挂载
public class HealthComponent : MonoBehaviour, IHealthSystem, IDamageable //继承了一个类，实现了两个接口
{
    [SerializeField] protected HealthProfile profile;

    [Header("防御")]//给一个标题，归类用的
    [Tooltip("护甲值：100 点 = 50% 减伤（边际递减公式）。以后可被装备/buff 动态修改。")]
    [Min(0f)]
    [SerializeField] protected float armor;

    protected float _currentHealth; //封装成外面只有通过TakeDamage这道门才能走，但是如果是重置血条可以直接改，因为protected本来就可以让子类直接访问和修改
    protected bool _isAlive = true;

    // ==================== 兑现IHealthSystem ====================
    public float MaxHealth => profile != null ? profile.maxHealth : 100f;
    public float CurrentHealth => _currentHealth;
    public bool IsAlive => _isAlive;
    public float Armor => Mathf.Max(0f, armor);
    
    //声明委托变量
    //event是加在委托变量面前的锁，Action<>是C#的委托模版
    public event Action<float, float> OnHealthChanged;
    //观察者模式   声明 → 订阅 → 触发
    //①委托声明和触发：委托在父类 HealthComponent 声明、由父类在扣血时 ?.Invoke 触发；
    //②订阅：表现层 HealthBarUI 用 += 订阅自己的刷新方法。数据方只喊不听，订阅方只听不改，两边解耦——这就是观察者模式。

    public event Action OnDied;
    // ==================== IHealthSystem ====================



    // ==================== 兑现IDamageable ======================
    public event Action<DamageInfo> OnDamaged;

    //受伤唯一入口
    public virtual void TakeDamage(DamageInfo info)//DamageInfo是结构体，值类型
    {
        // 边界条件 1：数值合法性（NaN/负数/0 直接拒绝）
        if (!DamageCalculator.IsValidDamage(info.Amount))
        {
            Debug.LogWarning($"[Health] 非法伤害值 {info.Amount}，已忽略。", this);
            return;
        }

        // 边界条件 2：死亡锁，死后不再结算任何伤害
        if (!_isAlive) return;

        // 伤害修正：默认走护甲公式，True 伤害无视护甲；
        // 护盾/无敌帧/格挡由子类 override 本方法或 ModifyIncomingDamage 实现
        float finalDamage = info.Type == DamageType.True
            ? info.Amount
            : ModifyIncomingDamage(info.Amount);

        // 修正后伤害为 0（如护盾完全抵消）→ 不扣血、不触发受击事件
        if (finalDamage <= 0f) return;

        _currentHealth = Mathf.Max(0f, _currentHealth - finalDamage);//这里是掉血逻辑，通过TakeDamage这道门来这掉血，这里卡到了0，扣不成负数

        OnDamaged?.Invoke(info);
        OnHealthChanged?.Invoke(_currentHealth, MaxHealth);//触发，调用存到委托里面的所有方法，这个是c#的委托里面的Invoke和unity的管时间Invoke区分开

        if (_currentHealth <= 0f)
        {
            _isAlive = false;
            OnDied?.Invoke();
            HandleDeath();
        }
    }
    // ==================== IDamageable ======================



    void Awake()
    {
        _currentHealth = MaxHealth;
    }

    void Start()
    {
        // 显式初始化协议：所有 Awake 完成后再广播初始值，
        // 此时 UI 的 OnEnable 订阅必然已完成，消除两者 Start 先后顺序的不确定性。
        OnHealthChanged?.Invoke(_currentHealth, MaxHealth);
    }



    /// <summary>
    /// 承伤修正钩子（模板方法模式）。
    /// 子类重写示例：
    ///   - 护盾优先：先扣护盾值，溢出部分 base.ModifyIncomingDamage(remain)
    ///   - 临时减伤：return base.ModifyIncomingDamage(raw) * 0.5f
    /// </summary>
    protected virtual float ModifyIncomingDamage(float rawDamage)
        => DamageCalculator.Calculate(rawDamage, Armor);

    // ==================== 治疗 ====================

    public virtual void Heal(float amount)
    {
        if (!_isAlive) return;
        if (!DamageCalculator.IsValidDamage(amount)) return;

        float before = _currentHealth;
        _currentHealth = Mathf.Min(MaxHealth, _currentHealth + amount);

        // 满血时不产生无意义的事件
        if (!Mathf.Approximately(before, _currentHealth))
            OnHealthChanged?.Invoke(_currentHealth, MaxHealth);
    }

    /// <summary>
    /// 子类专用：手动广播当前血量。
    /// 用于"不走 Awake/Start 初始化"的路径——对象池复活时组件是复用的，
    /// Awake/Start 不会再次执行，需要复活方重置数据后手动通知 UI 同步。
    /// </summary>
    protected void NotifyHealthChanged() => OnHealthChanged?.Invoke(_currentHealth, MaxHealth);

    //默认死亡处理，角色死亡之后，过一段时间吧物体销毁掉
    protected virtual void HandleDeath()//virtual虚方法，子类可以重写
    {
        if (profile != null && profile.destroyDelay > 0f)//profile != null：profile是外部拖进来的数据资产，如果忘了拖的话直接写profile.destroyDelay会报错
            Destroy(gameObject, profile.destroyDelay);
    }
}
