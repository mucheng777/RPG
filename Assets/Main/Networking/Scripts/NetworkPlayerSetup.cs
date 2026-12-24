using Mirror;
using UnityEngine;

/// <summary>
/// 联机玩家入口（挂在玩家预制体根物体上）。
///
/// 职责只有一件事：分清"我控制的角色"和"别人的角色"。
/// 因为 PlayerController / PlayerDash / AttackHitDetection 这些脚本每帧读本机键鼠，
/// 别的角色身上如果还留着它们，就会跟着你的键盘一起动 —— 所以要在别人的角色上关掉。
///
/// 为什么不直接改 PlayerController：
///   原有脚本一行都不用改，所有联机逻辑集中在这个 Networking 目录里，
///   单机玩法完全不受影响。以后要做"服务器权威"，也在这里加代码，不动玩法层。
/// </summary>
public class NetworkPlayerSetup : NetworkBehaviour
{
    // 每个角色生成到本机时都会进来一次（我的角色 + 别人的角色）
    public override void OnStartClient()
    {
        // 我控制的那一个：什么都不能关，直接返回
        if (isLocalPlayer) return;

        // 别人的角色：关掉所有"本地玩家专用"的脚本
        Disable<PlayerController>();     // 读键鼠，驱动移动/攻击/冲刺（不关就会两边一起动）
        Disable<PlayerDash>();           // 冲刺计时（新加的）
        Disable<AttackHitDetection>();   // 用本机动画进度判命中，普通攻击会误伤

        // 生命周期桥会把"自己"注册进 GameManager，
        // 别人的角色注册进去后，本机死亡面板会认错人，所以直接删掉
        RemoveLifecycleBridge();
    }

    private void RemoveLifecycleBridge()
    {
        var bridge = GetComponent<PlayerLifecycleBridge>();
        if (bridge == null) return;

        // Destroy 会触发 OnDisable → 自动从 GameManager 注销自己
        Destroy(bridge);
    }

    // 小工具：有就关，没有就算了
    private void Disable<T>() where T : Behaviour
    {
        var component = GetComponent<T>();
        if (component != null) component.enabled = false;
    }
}
