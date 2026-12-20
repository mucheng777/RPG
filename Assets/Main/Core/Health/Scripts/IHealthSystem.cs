using System;

/// <summary>
/// 接口，接口永远不能挂载，只能写能做什么，不能写做了什么
/// 生命值系统数据契约（查血 + 听血条变化 + 加血）。
/// 任何有血量的角色（玩家 / 敌人 / NPC / 可破坏物）实现此接口。
///
/// 设计意图：
///   - UI（HealthBarUI）、治疗技能、任务系统等"读血量"的一方只依赖本接口，
///     永远拿不到 TakeDamage，无法绕过伤害管线直接改血（接口隔离原则）。
///   - "造成伤害"的能力放在另一个契约 IDamageable，二者可独立实现。
///
/// 获取方式：GetComponent&lt;IHealthSystem&gt;()（与 HealthComponent 同一 GameObject）。
/// </summary>
public interface IHealthSystem
{
    float MaxHealth { get; } // 最大血量（只读）

    float CurrentHealth { get; } // 当前血量（只读，范围 0 ~ MaxHealth）

    bool IsAlive { get; } // 是否存活

    event Action<float, float> OnHealthChanged;   // 血量变化事件（观察者模式）。UI 订阅此事件刷新，禁止每帧轮询 CurrentHealth。

    event Action OnDied; //死亡事件（仅触发一次，死亡锁保证）

    void Heal(float amount); //治疗（超出上限自动截断；死亡状态无效）
}
