# 联机功能开发交接文档 · 给下一个 agent

> 用途：把「给这个单机 3D 动作 RPG 加上双人联机」的方案、现状、步骤、坑一次讲清。
> 本项目路径：`E:/UnityProject/RPG`｜Unity `2022.3.62f3c1`｜URP `14.0.12`｜Input System `1.14.2`
> 状态：**方案已定，代码未开始**。用户本人正在做 Shift 冲刺，尚未提交。
> 最后更新：2026-12-23

---

## 0. 任务与硬约束（违反会被用户骂）

- **用户是初学者**：有架构概念，但没读过实现细节。讲东西先说人话，再指到具体文件 + 行号，别堆术语。
- **先讲后改，一步一步来**：每次只讲一小步（或只改一小步），改完必须列出改了哪些文件、哪些行、diff 是什么。
  用户原话：「你连接的是我的项目文件夹，非必要不要动我源代码」「先别一上来就碰项目啊」「不显示代码哪里动了」。
  **未经明确同意，不要动任何源文件；更不要顺手改 README、导包、录视频。**
- 全程中文，代码注释也中文。
- 用户明确目标：**继续往下做功能**，不是为了投面试包装。不要反复劝他出包、录视频、刷 README。
- 不确定项留白让用户自己填，不要替他猜偏好（例如角色名字、服务器 IP、端口、视觉风格）。

---

## 1. 项目现状快照

### 1.1 规模与结构
- `Assets/Main/` 分三层：`Core`（通用能力）/ `Gameplay`（玩法）/ `Flow`（流程），共 **63 个 C# 脚本**（含 4 个编辑器工具脚本）。
- **0 个 asmdef、0 个 namespace、0 个单元测试**，全部在 `Assembly-CSharp`。
- 场景只有 `Assets/Scenes/01-GameScene.unity`（Build Settings 只勾了这一个）；100 个 GameObject，`Ground` 600×600，但 `Environment` 下只有 `Level1/2/3` + `LouTi` 几个 Cube，2 个 `SpawnArena`（Chomper 5 只 / Spitter 2 只，靠近按 F 触发）。
- 场景有 6 个 Canvas，全是 `Screen Space Overlay`。

### 1.2 关键文件锚点（已核对）

| 模块 | 文件 | 关键行 |
|---|---|---|
| 玩家输入 | `Assets/Main/Gameplay/Player/Input/PlayerControls.inputactions` | `Move` 10、`Sprint` 37、`<Keyboard>/leftShift` 259 |
| 玩家输入逻辑 | `Assets/Main/Gameplay/Player/Scripts/Controller/PlayerController.cs` | `Update()` 42–66；冲刺 47、移动 54–55、攻击 62 |
| 移动 | `.../Controller/PlayerLocomotion.cs` | `moveSpeed = 6f` 16、`UpdateLocomotion()` 44、`GetHorizontalMove()` 75–79 |
| 动画参数 | `.../Controller/PlayerAnimator.cs` | `targetSpeed` 26、`SetFloat(SpeedHash, ...)` 29 |
| 冲刺（开发中，未提交） | `.../Controller/PlayerDash.cs` + `EllenForwardDash.anim` | 由 `PlayerController` 的 `_dash` 驱动 |
| 根运动 | `.../Controller/RootMotionController.cs` | `OnAnimatorMove()` 31–47，Attack1~4 + `Dash` 吃动画位移 |
| 血量 | `Assets/Main/Core/Health/Scripts/HealthComponent.cs` | `TakeDamage` 53、`OnHealthChanged` 77/99/125、`NotifyHealthChanged` 133 |
| 血量接口 | `.../Health/Scripts/IHealthSystem.cs`、`IDamageable.cs` | 只读状态 + 事件 vs 受伤入口分离 |
| 玩家血条 | `Assets/Main/Core/Health/UIScripts/HealthBarUI.cs` | 订阅 67–79、`Update` 113–137、`controlVisibility` 42 |
| 敌人血条 | `Assets/Main/Core/Health/UIScripts/EnemyHealthBar.cs` | `LateUpdate` 53–69、朝向 59、`SetVisible` 72–76 |
| 血条 prefab | `Assets/Main/Core/Health/Prefabs/EnemyHealthBarCanvas.prefab` | World Space (`m_RenderMode: 2`) |
| 对象池 | `Assets/Main/Core/ObjectPool/Scripts/PoolManager.cs`、`ObjectPool.cs` | `Instance` 20、Spawn/Despawn |
| 敌人 AI | `Assets/Main/Gameplay/Enemy/Scripts/EnemyBrain.cs` | NavMesh 追击 |
| 刷怪点 | `Assets/Main/Gameplay/Enemy/Scripts/SpawnArena.cs` | `StartWave()` 附近，`PoolManager.Spawn` |
| 流程状态 | `Assets/Main/Flow/Scripts/GameManager.cs` | `Instance` 31、`Time.timeScale` 219/247 |
| 流程 UI | `Assets/Main/Flow/UIScripts/UIManager.cs`、`MainMenuPanel.cs` | `Instance` 28 |
| 音频 | `Assets/Main/Core/Audio/Scripts/AudioManager.cs`、`AudioCue.cs` | `Instance` 25 |
| 顿帧 | 命中反馈相关脚本 | 用 `Time.timeScale` 做全局顿帧 |

### 1.3 当前未提交改动（别误当成已提交基线）

`git status` 里有用户正在做的 Shift 冲刺：`PlayerDash.cs`（新）、`EllenForwardDash.anim`（新）、`PlayerController.cs`、`RootMotionController.cs`、`PlayerAnimatorController.controller`、`PlayerControls.cs/.inputactions`、`01-GameScene.unity`。**动手前先跟他确认是否把这批改动提交或保留。**

---

## 2. 目标与非目标

### MVP 目标（第 1 版只做这些）
- 两个人能进入同一个世界，**互相看到对方、能跑、能打、血条对得上**。
- 你电脑当主机（Host），朋友电脑连进来；先用**同一个 Ellen 角色**，不区分职业外观。
- 先在编辑器内双实例测试，再局域网两台电脑测试，最后打包发给朋友。

### 明确不做（别自作主张加）
- ❌ 不做 P2P、不做先买云服务器、不做 Dedicated Server
- ❌ 不做存档 / 读档
- ❌ 不做角色选择 / 多角色
- ❌ 不做账号登录、不做数据库
- ❌ 不改 README、不录演示视频、不出发布包（除非用户另外要求）

---

## 3. 技术选型

| 选择 | 结论 | 理由 |
|---|---|---|
| 网络模型 | **Host（主机模式）** | 你电脑同时跑服务器和本地客户端，朋友连你；2~4 人最省事，不用租服务器 |
| 框架 | **Mirror**（免费开源，Asset Store / GitHub） | 2022.3 兼容、Host 支持成熟、中文资料多、概念贴近 Unity；比 NGO 更好上手 |
| 传输层 | Mirror 默认 KCP（UDP，端口 `7777`） | 够用；大型游戏才需要自研可靠 UDP / QUIC |
| 同步策略 | 服务器权威 + 客户端预测 + 状态同步 + 插值 | 和大型游戏是同一套原理，只是规模小 |

**为什么不选 P2P**：每个客户端各算各的，状态容易打架，NAT 穿透坑更多。
**为什么不上专用服务器**：现在只有 2 个人，Host 已足够；且 Host 写对权威守卫后，以后换 Dedicated Server 几乎不用重写逻辑。

---

## 4. 架构与权威原则

```
你的电脑（Host）
├─ 服务器 Server（说了算：伤害 / 血量 / 敌人 AI / 掉落 / 场景切换）
└─ 本地客户端（读自己的输入、播动画、显示血条）

朋友电脑（Client）
└─ 只发输入与攻击意图 → 收服务器广播的位置/血量/动画 → 本地显示
```

**唯一铁律：所有"计算结果"只在服务器做，客户端只负责显示和上报输入。**

- 伤害由服务器算 → 血量 `[SyncVar]` 广播 → 客户端 `OnHealthChanged` 事件照旧触发 → **`HealthBarUI` 基本不用改**（这是现有接口分层的红利）。
- 敌人 AI / NavMesh 只在服务器跑；客户端不需要 NavMesh 也能看到怪移动（靠 `NetworkTransform`）。
- 特效、音效、震屏不同步音频本身，只由服务器 `[ClientRpc]` 通知两端各自播。
- 位置同步用 `NetworkTransform`（自带插值）；不要每帧硬改 `transform.position`。

---

## 5. 逐模块改造清单

| 现有模块 | 改造方向 | 注意 |
|---|---|---|
| `PlayerController.cs` | 继承 `NetworkBehaviour`；只有 `isLocalPlayer` 才读输入；冲刺/攻击输入上报服务器 | 47/54/62 行的输入守卫要保留 |
| `PlayerLocomotion.cs` | `CharacterController.Move` 只能在拥有者/服务器调用；挂 `NetworkTransform` 同步位置朝向 | 不要两边同时 Move，会拉扯抖动 |
| `PlayerAnimator.cs` | 用 `NetworkAnimator` 同步状态/参数，或由同步速度推算 `Speed` | 避免两端动画不同步 |
| `PlayerDash.cs` + `RootMotionController.cs` | **冲刺状态要同步**，Root Motion 位移只在一侧应用（拥有者本地预测 + 服务器校验，或统一由服务器驱动） | 这是当前项目特有的新坑，见 §7.5 |
| `HealthComponent.cs` | `_currentHealth` 改 `[SyncVar]`；`TakeDamage` 入口加 `if (!isServer) return;` | 保证 `OnHealthChanged` 仍广播给客户端 UI |
| `AttackHitDetection.cs`、`EnemyMeleeAttack.cs`、`EnemyRangedAttack.cs` | 命中判定只在服务器跑；扣血由服务器调用；特效/音效/震屏走 `[ClientRpc]` | 别让客户端自己扣血 |
| `EnemyBrain.cs` | AI 只在服务器跑；加 `if (!isServer) return;` | 客户端不需要 NavMesh |
| `SpawnArena.cs` | 按 F 只由拥有者发给服务器，服务器刷怪并 `NetworkServer.Spawn` | 见 §7.3 对象池冲突 |
| `Inventory` / `Loot` 相关 | 掉落由服务器生成并 Spawn；拾取由服务器裁决后同步背包 | 防止两边抢到同一件 |
| `GameManager.cs` / `UIManager.cs` | `GameState` 由服务器同步；场景切换用 `NetworkManager.ServerChangeScene` | 见 §7.4 |
| `MainMenuPanel.cs` | 加「开始主机 / 加入游戏（输入 IP）」按钮 | 用 Mirror 的 `NetworkManagerHUD` 先验证，再替换成正式 UI |
| `AudioManager.cs` / `AudioCue.cs` | 各端本地播，不用同步音频数据 | 只同步触发事件 |

---

## 6. 分阶段实施路线（每阶段独立验收）

### 阶段 1 · 装 Mirror，同步两个 Ellen
- 装 Mirror → 场景加 `NetworkManager` + `NetworkManagerHUD`，注册 Ellen prefab。
- 玩家 prefab 挂 `NetworkIdentity` + `NetworkTransform`；`PlayerController` 只让 `isLocalPlayer` 读输入。
- **验收**：编辑器开两个窗口，Host + Client 连 `127.0.0.1`，能看到两个 Ellen，一个动另一个也动。
- **不要做**：先别碰血量、敌人、背包。

### 阶段 2 · 血量与攻击同步
- `HealthComponent._currentHealth` 改 `[SyncVar]`，`TakeDamage` 服务器守卫。
- `AttackHitDetection` 判定归服务器，特效/音效 ClientRpc。
- **验收**：你打朋友，两边血条掉同样的数值；`HealthBarUI` 不用重写。

### 阶段 3 · 敌人 AI、掉落、背包归服务器
- `EnemyBrain` / `EnemyMeleeAttack` / `EnemyRangedAttack` / `EnemyLootDropper` / `Inventory` 加服务器守卫与同步。
- **验收**：两边看到的怪位置、血量、掉落物一致，拾取不冲突。

### 阶段 4 · SpawnArena 与对象池联机化
- 按 F 走服务器刷怪；处理 `ObjectPool` 与 `NetworkServer.Spawn` 的关系（见 §7.3）。
- **验收**：你在主机按 F，两边同时出现同一批怪，击杀后两边同时消失。

### 阶段 5 · 正式入口与两台电脑实测
- 主菜单加 Host / Client 按钮，替换临时 HUD；局域网 IP + 防火墙打通；打包整个文件夹发朋友。
- **验收**：两台电脑同一 WiFi，朋友点开 exe 输入 IP 能进来一起打。

### 阶段 6（可选，之后再做）
- Tailscale 异地联机、JSON 存档（服务器侧）、角色选择、Dedicated Server 部署。

---

## 7. 本项目特有的坑（务必提前规避）

### 7.1 Host 模式同一进程里服务器与客户端代码同时运行
Host 不是两个独立程序，而是同一 Unity 进程里同时跑服务器逻辑和本地客户端逻辑。
- 所有"计算"入口必须 `if (!isServer) return;`：`TakeDamage`、`EnemyBrain`、`SpawnArena`、掉落等。
- 现有 7 个静态单例（`GameManager.Instance`、`PoolManager.Instance`、`AudioManager.Instance`、`UIManager.Instance`、`InteractionCursorGate.Instance`、`InventoryUI.Instance`、`ThirdPersonCamera.Instance`）会被两端共用，**状态只能由服务器写**。

### 7.2 `Time.timeScale = 0` 顿帧
`GameManager.cs` 219 行用全局 `timeScale` 暂停，`Time.time`（受 timeScale 影响）参与网络心跳/超时计时，联机后可能误判断线或心跳停滞。
- 处理方案：联机版改为不暂停网络时间（用 `Time.unscaledDeltaTime` / 独立心跳计时），或只定格动画不缩放全局时间。

### 7.3 对象池 × NetworkSpawn 双重管理
`ObjectPool` 是提前 `Instantiate` 好再 `SetActive(false)`；Mirror 要求同步物体挂 `NetworkIdentity`、在 `NetworkManager` 的 Spawnable Prefabs 注册，并由服务器 `NetworkServer.Spawn` 生成。
- **第一版建议**：网络物体先不走对象池，让 Mirror 自己生成/销毁；阶段 4 联机跑通后再接回池（取池 → `NetworkServer.Spawn`，回收 → `NetworkServer.Despawn` → 归还池），绝不能两边各管一份生命周期。

### 7.4 场景切换
必须用 `NetworkManager.ServerChangeScene`，不能各客户端自己 `SceneManager.LoadScene`，否则进不同场景或被踢。

### 7.5 冲刺的 Root Motion（用户当前正在做）
`RootMotionController.cs` 35–37 行把 Attack1~4 + `Dash` 的 `deltaPosition` 直接 `_controller.Move(delta)`。联机后如果服务器和客户端都执行这段，位移会双倍或不同步。
- 处理方案：明确"谁负责冲刺位移"（推荐拥有者本地预测 + 服务器校验并广播结果），`Dash` 状态用 `NetworkAnimator` 或同步 bool 广播，非权威侧只播动画不重复位移。

---

## 8. 测试与联机操作步骤（不导出也能测）

### 8.1 编辑器内（阶段 1~4 全程用这个）
1. 装 **ParrelSync**（免费，克隆工程开第二个 Unity 实例，共享同一 Assets；不想装就复制整个工程文件夹）。
2. 实例 A 点 `Host`，实例 B 点 `Client`，地址填 `127.0.0.1`，端口 `7777`。

### 8.2 局域网两台电脑
1. 两台连同一个 WiFi。
2. 主机点 `Host`；用 `ipconfig` 查主机 IPv4（形如 `192.168.1.23`）。
3. 朋友点 `Client` 填该 IP + `7777`。
4. 连不上按序排查：**IP 填错 → Windows 防火墙未放行 Unity/端口 7777（UDP）→ 不在同一网络**。

### 8.3 打包发给朋友
- Build Settings → Platform Windows → **Build 到一个空文件夹**，产出 `RPG.exe` + `RPG_Data/` + `UnityPlayer.dll` 等。
- **必须把整个文件夹压缩发送**，只发 exe 跑不起来。
- 同一个 exe 里做「开始主机 / 加入游戏」两个按钮即可，不用单独出 Server 包。
- `.gitignore` 忽略了 `*.exe`/`*.zip`，走微信/网盘/GitHub Release，不要靠 Git 传。

### 8.4 异地联机（不在同一 WiFi）
- **Tailscale**（免费）：两台都装、登录、互加，朋友用 `100.x.x.x` 虚拟 IP 连。不用公网 IP、不用路由器端口映射、不用买服务器。
- 以后要长期多人再租云服务器跑 Dedicated Server。

---

## 9. 后续再做（现在别碰）

- **存档**：等联机稳定后做；**必须存服务器**（`Application.persistentDataPath` 的 JSON，字段：血量、背包、位置、波次），各存各的会进度不一致。
- **角色选择**：网络身份是 `NetworkConnectionToClient` → 服务器 Spawn 的 PlayerObject。以后客户端请求角色列表 → 选 `characterId` → 服务器 Spawn 对应 prefab，属性从 ScriptableObject 读（照搬现有 `HealthProfile`/`EnemyProfile` 经验）。
- **两人共用同一个 Ellen**：完全可行，服务器给每个连接各 Spawn 一个 Ellen 实例，只是外观一样，不冲突。

---

## 10. 与大型游戏架构的关系（回答用户顾虑用）

**不是两套东西，是同一套原理的"小号版"和"工业版"**：

| 通用原理（不会淘汰） | 大型游戏里的升级 |
|---|---|
| 服务器权威 | 专用服务器集群，主机不能作弊、不会一掉全散 |
| 状态同步 + 插值 | AOI 兴趣管理（只同步附近的人）+ 增量快照 + 量化压缩 |
| 客户端预测 + 和解 | 加回滚重演、更细的校准 |
| RPC 广播 | 按区域/频道过滤广播 |
| 心跳与超时 | 会话管理与断线重连服务 |
| 对象池 / 实体池化 | 一样 |
| KCP 可靠 UDP | 自研或改 KCP/QUIC |
| JSON 本机存档 | 账号认证 + 数据库 + 存档服务 |

Host 的硬限制（性能天花板、主机作弊、主机掉线全房散、NAT 穿透）正是以后要升级的方向；**因为是从第一天就按"服务器说了算"写的，把服务器单独 Build 到机房机器上时，服务器逻辑基本不用重写**。判断没白学的标准：能答出「为什么伤害必须服务器算」「为什么客户端要插值」「主机掉线为什么全房都断」。

---

## 11. 下个 agent 的工作流约定

1. 先跟用户确认从 §6 的哪一阶段开始，**一次只讲/只做一小步**。
2. 动手前先说明要改哪几个文件、哪几行、为什么；改完贴出 diff。
3. 不要顺手清理无关代码、不要刷 README、不要导出或录视频、不要改用户正在做的冲刺逻辑（除非该阶段明确要求联机化）。
4. 遇到不确定的设计选择（端口、角色名、是否关顿帧等），列出来让用户自己定，不要替他猜。
5. 所有新增代码注释用中文，并沿用项目现有风格：`[SerializeField] private` + `[Header]`/`[Tooltip]`、`OnEnable` 订阅 / `OnDisable` 注销、接口隔离、`NonAlloc` 避免 GC。
