using Mirror;
using UnityEngine;

/// <summary>
/// 远端角色的"动作"同步（攻击 1~4、冲刺）。
///
/// 为什么 NetworkAnimator 干不了这件事：
///   Mirror 的 NetworkAnimator 只在"代码直接 Play() 跳状态"时才发送状态包，
///   走状态机连线（Trigger / ExitTime）的切换它认为该由参数驱动，不发。
///   我们项目的攻击和冲刺全是连线 + Trigger，所以远端永远收不到，
///   表现出来就是：人在动、姿势站着 = 滑步、翻滚没有。
///
/// 所以这里只补这一件事：
///   主人自己身上 Attack 层的状态一变 → 告诉服务器 → 服务器广播 → 远端播同一个状态。
///   跑步用的 Speed 参数仍然是 NetworkAnimator 在同步，这里不重复做。
///
/// 挂载位置：Player 预制体根物体，Animator 字段拖根物体自己身上的 Animator。
/// </summary>
public class NetworkPlayerAnimation : NetworkBehaviour
{
    [Tooltip("玩家根物体上的 Animator")]
    [SerializeField] private Animator animator;

    // Attack 层在 Animator 里的序号（Base Layer 是 0，攻击/冲刺所在的 Attack 是 1）
    private const int AttackLayer = 1;

    // 上一次记下的状态，用来判断"变了没"
    private int _lastStateHash;

    // 在预制体上挂组件时会自动把同物体的 Animator 填上
    private void Reset()
    {
        animator = GetComponent<Animator>();
    }

    private void Update()
    {
        // 只有"我控制的那个角色"负责发包，别人的角色什么都不做
        if (!isLocalPlayer) return;

        // 转换刚开始时，当前状态还是上一个，目标状态要用 GetNextAnimatorStateInfo 才拿得到
        AnimatorStateInfo state = animator.IsInTransition(AttackLayer)
            ? animator.GetNextAnimatorStateInfo(AttackLayer)
            : animator.GetCurrentAnimatorStateInfo(AttackLayer);

        if (state.fullPathHash == _lastStateHash) return;
        _lastStateHash = state.fullPathHash;

        // 第一帧只是初始化，不用发（远端本来就是默认状态）
        if (_lastStateHash == 0) return;

        CmdPlayState(state.fullPathHash, AttackLayer, state.normalizedTime);
    }

    // 客户端 → 服务器
    [Command]
    private void CmdPlayState(int stateHash, int layer, float normalizedTime)
    {
        RpcPlayState(stateHash, layer, normalizedTime);
    }

    // 服务器 → 所有客户端
    [ClientRpc]
    private void RpcPlayState(int stateHash, int layer, float normalizedTime)
    {
        // 自己这边本来就在播，不用再插一刀
        if (isLocalPlayer) return;

        animator.Play(stateHash, layer, normalizedTime);
    }
}
