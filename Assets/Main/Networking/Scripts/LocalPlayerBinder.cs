using Mirror;
using UnityEngine;

/// <summary>
/// 把场景里"只有一份"的东西（主相机、屏幕血条）接到"运行时才生成"的本地玩家身上。
///
/// 为什么需要它：
///   联机后玩家不再摆在场景里，而是由 NetworkManager 从预制体生成，
///   于是相机原来的 Follow Target、HUD 血条原来的 Target 都会变成 None。
///   本脚本等本地玩家一出现，就把这两处接回去，只接一次。
///
/// 挂载位置：HUDCanvas（场景里的 UI 根物体），不要挂在玩家身上。
/// </summary>
public class LocalPlayerBinder : MonoBehaviour
{
    [Tooltip("HUD 上的血条（HealthBarUI 组件）。不填则只绑相机")]
    [SerializeField] private HealthBarUI playerHealthBar;

    private GameObject _boundPlayer;

    void Update()
    {
        // 已经绑好了就不再每帧查
        if (_boundPlayer != null) return;

        // 本地玩家：Host（主机）自己也算本地玩家
        var localPlayer = NetworkClient.localPlayer;
        if (localPlayer == null) return;

        Bind(localPlayer.gameObject);
    }

    private void Bind(GameObject player)
    {
        _boundPlayer = player;

        // 1) 相机跟随本地玩家
        var camera = ThirdPersonCamera.Instance;
        if (camera != null) camera.followTarget = player.transform;

        // 2) 屏幕血条绑定本地玩家的血量数据
        if (playerHealthBar == null) return;

        var health = player.GetComponent<IHealthSystem>();
        if (health != null) playerHealthBar.Bind(health);
    }
}
