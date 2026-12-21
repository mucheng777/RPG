# 简历面试辅导 · 交接记忆文档

> 给下一个 agent 用。读完这份就不用重复问了。
> 项目路径：`e:\UnityProject\RPG`｜Unity 2022.3.62f3c1｜最后更新 2026-12-21

---

## 0. 这个任务是什么

用户在准备 **Unity 客户端寒假实习**（时间紧）。他手上这份简历是自己投的岗位要求，但项目 90% 是 AI 写的，**知识点他自己讲不出来**。

目标不是背书，是：**对着自己项目的真实源码，把简历上每一条技术栈讲明白，讲不明白的就降低简历的说法。**

流程约定（用户定的，不要改）：
1. 我先出题 → 用户用大白话回答 → 我判断对错并纠偏
2. 讲完一个知识点，**必须给出项目里的具体脚本 + 行号锚点**，方便他打开对照、写注释
3. 他答不上来的，就把简历这条改得符合真实水平（不是硬补）
4. 全部过完，再动简历文案

---

## 1. 硬约束（违反会被用户骂）

- **非必要不要改源代码。** 原话：「你连接的是我的项目文件夹，非必要不要动我源代码」
- 全程中文，代码注释也中文
- 用户是初学者：**只有架构概念，没有实现细节**。讲东西要通俗、要举例、要落到他那行代码
- 他明确说过「先别一上来就碰项目啊，先说八股那种」。**先讲后改**
- 他要求「一步一步地问」，一次出一题或一小批，不要一次甩十个问题
- 他会把答案写纸上，所以每个知识点要能独立成段

---

## 2. 用户真实水平（Q1-Q3 的表现记录）

这是判断教学深度的关键依据。

| 题 | 他的回答 | 真实水平 |
|---|---|---|
| 封装/继承/多态 | 「封装是黑盒可以调用，继承是弄一个父类子类围绕着加新的，代码复用吧，多态忘了，项目里真不会，带 override 的是」 | 封装、继承能说人话；**多态完全空**，只记得 `override` 这个关键字 |
| 接口 vs 抽象类 | 「一个是固定必须按照那个标准，一个可以不按照，我项目那个分开防止耦合」 | 有直觉（契约 vs 解耦），但**说不出「能不能有实现」这个核心差别** |
| struct vs class | 「值类型在栈上，引用类型在堆上，引用类型改地址指向的值，值类型是复制，项目里那个我不会」 | 背过八股，**正确**；但举不出项目里的实例 |

**判断：他属于「八股背过一点、代码没读进去」的类型。**
凡是问「你项目里哪里用了」，他基本都答「不会」。所以：
- 每讲一个概念，第一句先说人话定义，第二句立刻指到他的文件行号
- 不要用「组合优于继承」这种抽象词，要落成「你看这行代码在干嘛」

---

## 3. 简历原文（要辅导的对象，别改动原文，改的时候另开一节）

### 技术栈

```
C#：熟悉面向对象（封装，继承，多态），接口抽象，委托事件，泛型，ScriptableObject 数据资产。
Unity引擎：熟悉UGUI，Input System，NavMesh，Animator状态机，Root Motion，第三人称相机，了解AudioMixer，Profiler。
计算机基础：了解计算机网络（TCP/UDP、HTTP）、操作系统。
数据结构与算法：熟悉常用的数据结构，具备常见算法解题能力。
架构：了解游戏架构设计，熟悉常见设计模式（单例、工厂、观察者、对象池）。
版本控制：熟练使用 Git 进行代码管理与团队协作，文件规范（Core/Gameplay/Flow）。
shader编程：了解ShaderLab 语法，顶点/片元着色器，了解光照模型与常见渲染效果实现，了解URP 渲染管线，会使用 Shader Graph 制作材质效果。
```

### 项目经历

```
UnityRPG    2026-01 至 2026-01
客户端开发
项目地址：
基于 Unity 2022 + URP + Input System + NavMesh，采用 Core/Gameplay/Flow 分层架构
· 实现四段连击战斗：通过 Animator 状态机 + 动画事件精确触发判定，结合 Root Motion 处理位移，解决手感问题
· 对象池（预制体为键）管理敌人/特效复用，利用 OnEnable/OnDisable 配对防重复订阅，配合 NonAlloc 减少 GC
· 完成敌人 AI、背包、掉落（加权随机）、音频（AudioMixer 分组）、血量、游戏流程共 7 个系统，ScriptableObject 数据资产驱动
```

---

## 4. 总进度表

### C# 条（当前正在过）

- [x] **Q1 封装 / 继承 / 多态** —— 已讲完，含代码锚点
- [x] **Q2 接口 vs 抽象类** —— 已讲完，含代码锚点
- [x] **Q3 struct vs class** —— 已讲完，含代码锚点
- [ ] **Q4 委托 / 事件** —— **未做，题目已备好（见 §5.4）**
- [ ] **Q5 泛型** —— **未做（见 §5.5）**
- [ ] **Q6 ScriptableObject** —— **未做（见 §5.6）**

### 剩余大条目（全部未开始）

- [ ] Unity 引擎条：UGUI、Input System、NavMesh、Animator 状态机、Root Motion、第三人称相机、AudioMixer、Profiler
- [ ] 计算机基础：TCP/UDP、HTTP、操作系统
- [ ] 数据结构与算法
- [ ] 架构与设计模式：单例、工厂、观察者、对象池
- [ ] 版本控制：Git
- [ ] Shader 编程：ShaderLab、顶点/片元、光照模型、URP、Shader Graph
- [ ] 最后：项目经历三条逐条深挖 + 简历文案改写

---

## 5. 各题已讲内容 + 代码锚点

> 下个 agent 直接用这些锚点，不要重新找。**行号是 2026-12-21 的快照，若用户改过代码需重新核对。**

### 5.1 Q1 封装 / 继承 / 多态（已完成）

**封装** —— 字段私有 + 只暴露属性/方法
- [HealthComponent.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/Health/Scripts/HealthComponent.cs#L27-L34)
  `protected float _currentHealth;` 和 `protected bool _isAlive;` 是受保护的，外面只能读 `CurrentHealth` / `IsAlive`，不能直接改血
- 同文件 `TakeDamage` 里 `_currentHealth = Mathf.Max(0f, _currentHealth - finalDamage)` —— 掉血只能走这个口子，保证不会掉成负数

**继承** —— 父类写公共流程，子类只管差异
- [HealthComponent.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/Health/Scripts/HealthComponent.cs#L60-L92) 是父类，`TakeDamage` 把「校验伤害 → 扣血 → 广播事件 → 判死」整套流程写死
- 子类只覆写死亡后的处理：
  - [EnemyHealth.cs](file:///e:/UnityProject/RPG/Assets/Main/Gameplay/Enemy/Scripts/EnemyHealth.cs#L29-L36) `HandleDeath` → 延迟回对象池
  - [PlayerHealth.cs](file:///e:/UnityProject/RPG/Assets/Main/Gameplay/Player/Scripts/Health/PlayerHealth.cs#L84) `HandleDeath` → **空实现，玩家死不销毁**

**多态** —— 父类/接口的引用，运行时调子类的实现。这是他最直观的证据，优先讲这个：
- [AttackHitDetection.cs](file:///e:/UnityProject/RPG/Assets/Main/Gameplay/Player/Scripts/Combat/AttackHitDetection.cs#L127) `var target = _hitBuffer[i].GetComponentInParent<IDamageable>();`
  代码不知道打到的是敌人还是玩家，只知道自己手里是个「能受伤的东西」
- 同文件 [L137](file:///e:/UnityProject/RPG/Assets/Main/Gameplay/Player/Scripts/Combat/AttackHitDetection.cs#L137) `target.TakeDamage(new DamageInfo(damage, transform, DamageType.Physical));`
  这一行调谁的方法？取决于运行时挂的是 `EnemyHealth` 还是 `PlayerHealth`
- 第二证据：[HealthComponent.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/Health/Scripts/HealthComponent.cs#L100-L101) `ModifyIncomingDamage` 是 `protected virtual`，子类可换算法

---

### 5.2 Q2 接口 vs 抽象类（已完成）

**核心结论（要让他记住这一句）**：
> 抽象类是「你是什么」，只能继承一个，可以有字段和实现；
> 接口是「你能干什么」，可以接很多个，只有约定（C# 8 前无实现、无字段）。

**他项目里的锚点**：
- 接口：[IHealthSystem.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/Health/Scripts/IHealthSystem.cs#L14-L36) —— 只有 `MaxHealth` / `CurrentHealth` / `IsAlive` 三个只读属性和两个事件 + `Heal`
- 接口：[IDamageable.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/Health/Scripts/IDamageable.cs#L8-L15) —— 只有 `OnDamaged` 事件 + `TakeDamage`
- 接口：[IRevivable.cs](file:///e:/UnityProject/RPG/Assets/Main/Flow/Scripts/IRevivable.cs)（玩家复活，放在 Flow 层）、[IPoolable.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/ObjectPool/Scripts/IPoolable.cs)（对象池回收）
- 抽象类：[HealthComponent.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/Health/Scripts/HealthComponent.cs#L15) 声明 `class HealthComponent : MonoBehaviour, IHealthSystem, IDamageable` —— **一个抽象父类 + 两个接口同时用**，这就是「继承管复用什么，接口管能当什么」
- 同文件 [L129-L133](file:///e:/UnityProject/RPG/Assets/Main/Core/Health/Scripts/HealthComponent.cs#L129-L133) `protected virtual void HandleDeath()` 有默认实现 —— 抽象/虚方法**可以带实现**，接口不行（那年代）

**接口隔离的真实例子**：`IHealthSystem` **故意不放 `TakeDamage`**。因为血条 UI 只需要「读血、订阅变化」，不该有「能伤害别人」的权限。这就是面试官爱问的「接口为什么要拆小」。

---

### 5.3 Q3 struct vs class（已完成）

**核心结论**：
- struct 是**值类型**，赋值时整个复制一份，改副本不影响原件；不能继承；适合小而短命的数据
- class 是**引用类型**，赋值只是复制地址，两个变量指向同一个对象；可以继承、可以为 null
- 补充（面试加分）：struct 在**栈**上（准确说是可能内联在容器里），class 在**托管堆**上，所以大量小数据用 struct 更省 GC

**他项目里的锚点**：
- struct：[DamageInfo.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/Health/Scripts/DamageInfo.cs#L8-L24) `public struct DamageInfo`，字段全是 `readonly`（`Amount` / `Source` / `Type`）
  → 传 `DamageInfo` 时会复制一份，接收方改了也影响不到发送方，天然安全
- enum：[DamageInfo.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/Health/Scripts/DamageInfo.cs) 里的 `DamageType { Physical, Magical, True }`，enum 本质也是值类型
- class（对比用）：[HealthProfile.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/Health/Scripts/HealthProfile.cs) —— 继承 `ScriptableObject`，是引用类型，所有用它的敌人**共享同一份资产**，改一处全生效

**追问预演**：为什么 `DamageInfo` 用 struct 不用 class？→ 因为它小（3 个字段）、每次攻击都要 new、传完就扔，用 class 会产生大量垃圾对象触发 GC。

---

### 5.4 Q4 委托 / 事件（**待做，题目已定**）

**要问的三问**：
1. 委托和事件有什么区别？为什么血条那边要写 `event Action<float, float>` 而不是直接 `public Action<float,float> OnHealthChanged`？
2. 你项目里为什么要在 `OnEnable` 里 `+=`、在 `OnDisable` 里 `-=`？不取消会发生什么？
3. 观察者模式在这里具体体现在哪一行？

**已备好的代码锚点**：
- 三个事件声明 → [HealthComponent.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/Health/Scripts/HealthComponent.cs#L36-L40)
  `OnHealthChanged` / `OnDied` / `OnDamaged`，类型都是 `Action<...>`
- 触发点 → 同文件 `TakeDamage` 里 `OnDamaged?.Invoke(info);`、`OnHealthChanged?.Invoke(...)`、`OnDied?.Invoke()`
  （`?.` 是空判断，没人订阅时不报错 —— 这是个小考点）
- 订阅/退订的配对 → 在 `InventoryUI.cs`（`Assets/Main/Gameplay/Inventory/UI/`）和 UI 脚本里找 `OnEnable` / `OnDisable`，让用户自己找出来
- 反向例子：`EnemyHealth` 是对象池复用的，如果不退订，池子回收再取出会**重复订阅**，一次掉血触发两次 UI 刷新 —— 这个坑项目里踩过，写进了工程规范

**讲法建议**：先说「委托 = 能存方法的变量」，再说「事件 = 加了锁的委托，外面只能 += / -=，不能直接 Invoke 清空」，最后指到 `?.Invoke` 那一行。

---

### 5.5 Q5 泛型（**待做，题目已定**）

**要问的两问**：
1. `ObjectPool<T> where T : Component` 里的 `<T>` 和图省事直接写 `ObjectPool` 用 `Transform` 有什么区别？
2. `Dictionary<GameObject, ObjectPool<Transform>>` 这种嵌套泛型在项目里干了什么活？

**已备好的代码锚点**：
- [ObjectPool.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/ObjectPool/Scripts/ObjectPool.cs#L18) `public class ObjectPool<T> where T : Component` —— **泛型 + 泛型约束**，`where T : Component` 是「约束」，保证 T 一定能当 Component 用（能挂 GameObject 上）
- [PoolManager.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/ObjectPool/Scripts/PoolManager.cs#L35-L36)
  `private readonly Dictionary<GameObject, ObjectPool<Transform>> _pools = new Dictionary<GameObject, ObjectPool<Transform>>();`
  → **以预制体为键**，一个预制体一个池
- 同文件 [L73](file:///e:/UnityProject/RPG/Assets/Main/Core/ObjectPool/Scripts/PoolManager.cs#L73) `pool = new ObjectPool<Transform>(prefab.transform, root, prewarmCount);`

**加分点**：泛型的好处是「编译期类型安全 + 不用装箱拆箱 + 不用为每种类型写一遍池子」。对比 `ArrayList`（object 装箱）说明。

---

### 5.6 Q6 ScriptableObject（**待做，题目已定**）

**要问的三问**：
1. ScriptableObject 和普通 `MonoBehaviour` 上的 `[SerializeField]` 字段，配数据有什么区别？
2. 和 JSON / Excel 配表比，它的好处和坏处各是什么？
3. 为什么改了 SO 的数值，Play 模式一停就还原？（编辑期 vs 运行期）

**已备好的代码锚点**：
- [HealthProfile.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/Health/Scripts/HealthProfile.cs) —— `maxHealth`、`destroyDelay`（血量和尸体销毁延迟）
- [EnemyProfile.cs](file:///e:/UnityProject/RPG/Assets/Main/Gameplay/Enemy/Scripts/EnemyProfile.cs) —— 敌人差异化配置，新增怪物不用写脚本
- [GameFlowProfile.cs](file:///e:/UnityProject/RPG/Assets/Main/Flow/Scripts/GameFlowProfile.cs) —— 流程配置（`restartReloadsScene` 控制重开是否重载场景）
- 使用处：[HealthComponent.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/Health/Scripts/HealthComponent.cs#L31) `public float MaxHealth => profile != null ? profile.maxHealth : 100f;`

**回答要点**：SO 是**资产文件**（.asset），存在磁盘上、进版本控制、可在 Inspector 里可视化编辑、多个对象共享同一份实例（省内存）、不随场景销毁。缺点是不方便程序外部（策划用 Excel）改、不支持热更、没有天然的表格批量编辑。

---

## 6. 简历必改项（已发现代码与简历不符的实证）

> 这些是**他讲不出来、且代码不支持**的说法，谈之前先攒着，最后一并改。

| 简历原话 | 代码实情 | 建议改法 |
|---|---|---|
| 「通过 Animator 状态机 + **动画事件精确触发判定**」 | [PlayerCombat.cs](file:///e:/UnityProject/RPG/Assets/Main/Gameplay/Player/Scripts/Combat/PlayerCombat.cs#L227-L228) 的 `MeleeAttackStart()` / `MeleeAttackEnd()` 是**空方法**；真正判定在 [AttackHitDetection.cs](file:///e:/UnityProject/RPG/Assets/Main/Gameplay/Player/Scripts/Combat/AttackHitDetection.cs#L77-L103)，用 `normalizedTime` 开窗口 + `OverlapSphereNonAlloc` | 「按动画进度（normalizedTime）开启命中窗口 + OverlapSphereNonAlloc 检测」 |
| 「2026-01 至 2026-01」 | 时间自相矛盾 | 改成 `2025-12 至 2026-01` |
| 「项目地址：」空着 | 没填 | 填 Git 链接，或整行删掉 |
| 「音频（**AudioMixer 分组**）」 | 需确认是否真建了 Mixer 资产，没建就删掉「Mixer 分组」 | 只留「音频系统（AudioCue 数据资产）」 |
| 「**会使用 Shader Graph 制作材质效果**」 | 项目里没有 Shader Graph 资产 | 降级为「了解 URP 渲染管线」或直接删 |
| 「熟悉 UGUI」 | 背包 UI 是他手动搭的（Hierarchy 搭建，非代码生成），可以讲 | 保留，但要能讲出 Canvas / RectTransform / 锚点 三件套 |

**已经被验证为真的部分（可以放心留着）**：
- Core / Gameplay / Flow 分层：`Assets/Main/` 下确实这么分
- 对象池以预制体为键：[PoolManager.cs](file:///e:/UnityProject/RPG/Assets/Main/Core/ObjectPool/Scripts/PoolManager.cs#L35-L36)
- OnEnable/OnDisable 配对防重复订阅：项目踩过这个坑，写进了规范
- NonAlloc 减少 GC：`OverlapSphereNonAlloc` + 复用 `_hitBuffer`
- 加权随机掉落、血量、游戏流程、背包、敌人 AI、音频：都有对应模块
- ScriptableObject 数据资产驱动：三个 Profile 都在

---

## 7. 项目路径速查（省得下个 agent 乱翻）

```
Assets/Main/Core/
  Health/Scripts/        HealthComponent.cs  HealthProfile.cs  DamageInfo.cs
                         IHealthSystem.cs  IDamageable.cs  DamageCalculator.cs
  Health/UI/             HealthBarUI.cs
  ObjectPool/Scripts/    PoolManager.cs  ObjectPool.cs  IPoolable.cs
  Audio/Scripts/         AudioManager.cs  AudioCue.cs  UIButtonSound.cs
Assets/Main/Gameplay/
  Player/Scripts/        PlayerController.cs  Controller/PlayerLocomotion.cs
                         Controller/PlayerAnimator.cs  Controller/RootMotionController.cs
                         Combat/PlayerCombat.cs  Combat/AttackHitDetection.cs
                         Combat/AttackStateBehaviour.cs
                         Health/PlayerHealth.cs  Camera/ThirdPersonCamera.cs
                         Input/PlayerControls.cs
  Enemy/Scripts/         EnemyProfile.cs  EnemyHealth.cs  EnemyBrain.cs  EnemyController.cs
                         EnemyMeleeAttack.cs  EnemyRangedAttack.cs  EnemyAnimator.cs
                         EnemyProjectile.cs  EnemyHitFeedback.cs  SpawnArena.cs
  Inventory/             Scripts/Inventory.cs  InventorySlot.cs  ItemDefinition.cs
                                   ItemType.cs  LootTable.cs  LootSpawner.cs
                                   EnemyLootDropper.cs  ItemPickup.cs
                                   ItemDragContext.cs  InteractionCursorGate.cs
                         UI/InventoryUI.cs  InventorySlotView.cs  PickupPromptUI.cs
Assets/Main/Flow/
  Scripts/               GameManager.cs  GameState.cs  GameFlowProfile.cs
                         PlayerLifecycleBridge.cs  IRevivable.cs  PauseInputHandler.cs
  UI/                    UIManager.cs  GamePanel.cs  DeathPanel.cs
                         PausePanel.cs  MainMenuPanel.cs
Assets/Main/Tests/PlayerLoseHPTestScript/HealthTestInput.cs   ← 测试用，忽略
Assets/Editor/AIAssistant/   ← 这是给用户自用的 AI 插件，与简历无关，别动
```

**分层含义（面试可讲）**：
- `Core` = 与玩法无关的通用能力（血量、对象池、伤害计算），任何游戏都能搬走
- `Gameplay` = 具体的玩家、敌人、背包
- `Flow` = 游戏流程（开始/死亡/复活/重开），把上面两层粘起来

---

## 8. 下个 agent 从哪继续

**直接做 Q4。** 开场别重复自我介绍，就说：

> 「继续 Q4，委托和事件。三问：……」

三问原文见 §5.4。等他答完，按他的实际回答纠偏，然后给锚点，再进 Q5。

**如果他中途转去做别的（他经常跳）**：优先级是
1. 他要改代码 / 修 bug → 先办，回来再继续
2. 他要问简历某个词 → 用 §3 原文对着讲，别改文案
3. 他要跳过某题 → 允许，但记下来「未考，简历这条存疑」，最后改写时按存疑处理

**绝对不要做的**：
- 不要一次把 Q4-Q6 三道全抛出来
- 不要改 `Assets/` 下任何源代码（除非他明确要求改某个功能）
- 不要动 `Assets/Editor/AIAssistant/`（他自用的 AI 插件）
- 不要说「这个很简单」这类话，他是真不会
