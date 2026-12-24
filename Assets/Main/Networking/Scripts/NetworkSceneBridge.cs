using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 联机场景桥：把「重新开始 / 返回主菜单」的场景重载交给 Mirror 来做。
///
/// 为什么必须交给 Mirror：
///   玩家不是摆在场景里的，是 StartHost 那一刻由 NetworkManager 生成的。
///   直接用 SceneManager.LoadScene 重载场景，Mirror 完全不知道这件事，
///   旧玩家跟着旧场景被销毁后，没有任何人再生成一个新的，
///   于是新场景里"角色没了，没法玩"。
///   用 NetworkManager.ServerChangeScene 换场景，Mirror 会在加载完成后
///   自动把玩家重新生成出来（NetworkManager.OnClientSceneChanged 里会 AddPlayer）。
///
/// 挂载位置：场景里挂 NetworkManager 的那个物体（它会 DontDestroyOnLoad，跨场景存活）。
/// </summary>
[RequireComponent(typeof(NetworkManager))]
public class NetworkSceneBridge : MonoBehaviour
{
    private NetworkManager _manager;

    void Awake()
    {
        _manager = GetComponent<NetworkManager>();

        // 接管流程层的场景重载入口。流程层只是调用一个委托，完全不需要认识 Mirror。
        GameManager.SceneReloadHandler = ReloadScene;
    }

    void OnDestroy()
    {
        // 退出运行时把钩子摘掉，避免静态字段残留到下一次 Play
        GameManager.SceneReloadHandler = null;
    }

    private void ReloadScene(string sceneName)
    {
        // Host / 服务器正在跑：交给 Mirror 换场景，它会在加载完成后重建玩家
        if (NetworkServer.active)
        {
            _manager.ServerChangeScene(sceneName);
            return;
        }

        // 没开网络：照旧直接重载场景（和以前的行为完全一致）
        SceneManager.LoadScene(sceneName);
    }
}
