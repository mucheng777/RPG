# AI 搭场景出错排查 & SceneHealth 工具交接文档

> 交接对象：下一个接手本项目（`e:\UnityProject\RPG`，Unity 2022.3.62f3c1 中国版）的 AI。
> 本文档只覆盖「AI 助手搭场景 + 场景体检工具」这一块，联机、存档等其他模块见根目录 `MULTIPLAYER_PLAN.md`、`INTERVIEW_PREP.md`。

---

## 一、背景

用户在用一个自研的 Unity 编辑器 AI 助手插件，让大模型直接在编辑器里搭场景。

插件位置：`Assets/Editor/AIAssistant/`

- `AIAssistantWindow.cs`：编辑器窗口，负责发请求、收回复、维护系统人设（prompt）
- `AIClient.cs`：HTTP 请求
- `AITools.cs`：让模型先查场景（`list_objects` / `inspect` / `selection` / `console`）
- `AIActionExecutor.cs`：把模型返回的 JSON 指令解析并执行（白名单 9 种 op，全部走 Undo）

流程：用户在窗口描述需求 → 模型返回 `{"actions":[...]}` → `AIActionExecutor.Parse` → `Apply` 逐条执行。

菜单入口：`Tools` → `AI 助手`（快捷键 `Ctrl+Shift+A`）。

---

## 二、这次出的问题

用户让 AI 建一个很大的战斗区域，结果：

- Hierarchy 里能看到所有节点和子节点
- 每个节点上确实有 Cube 自带的 Collider
- 但 **Scene 视图里什么都看不见**
- 点 `F` 聚焦也不行
- Scene 视图像卡住一样，滚轮缩放几乎没反应

---

## 三、根因（关键，别再踩）

模型输出的 JSON 里，每个物体的 `scale` 写成了 `{}`（空对象）。

`JsonUtility` 反序列化 `{}` 时，会为该字段创建一个 **非 null 但 x / y / z 全是 0** 的对象，而不是 null。于是原来的兜底逻辑失效。

原来的 `ApplyTransform`：

```csharp
if (a.scale != null) go.transform.localScale = a.scale.ToVector3();
else if (useDefaultWhenMissing) go.transform.localScale = Vector3.one;
```

因为 `a.scale != null` 成立，走了第一支，把 `localScale` 赋成了 `(0,0,0)`。

后果：

- 所有物体缩成一个点 → Scene 视图什么都看不见
- Collider 尺寸也随之塌成 0
- `F` 聚焦会缩到那个点上，看起来像"聚焦无效"
- Scene 视图的 pivot 被拉到零尺寸附近，滚轮每一步改变的相对比例极小，表现为"滚轮没反应"

---

## 四、已做的修复

### 1. `AIActionExecutor.ApplyTransform` 加兜底（真修复）

文件：`Assets/Editor/AIAssistant/AIActionExecutor.cs`（约 L353-L364）

```csharp
// 注意：模型给出 "scale":{} 这种空对象时，JsonUtility 会解析成一个
// 非空但 x/y/z 全是 0 的对象，如果直接赋值，物体就被缩成看不见的一个点了。
// 缩放 0 对建场景没有任何意义（想隐藏应该用 deactivate），所以一律当成"没给"。
if (a.scale != null && !IsZeroScale(a.scale)) go.transform.localScale = a.scale.ToVector3();
else if (useDefaultWhenMissing) go.transform.localScale = Vector3.one;
```

新增辅助方法：

```csharp
/// <summary>三个分量都是 0（或近似 0）的缩放</summary>
private static bool IsZeroScale(ActionVector3 v)
{
    return Mathf.Abs(v.x) < 1e-5f && Mathf.Abs(v.y) < 1e-5f && Mathf.Abs(v.z) < 1e-5f;
}
```

从此以后 AI 再输出 `"scale":{}`，新建物体一律按 `(1,1,1)` 处理。

### 2. 新增 `SceneHealth` 场景体检工具（救援用）

文件：`Assets/Editor/SceneHealth.cs`

全部菜单在 `Tools` → `场景体检` 下：

| 菜单项 | 作用 | 是否改场景 |
|---|---|---|
| 扫描异常物体 | 遍历场景所有 Transform，Console 打印「坐标为 NaN / 无穷 / 离原点太远的物体」和「localScale 带 0 分量的物体」，并自动选中出问题的根节点 | 只读 |
| 重置 Scene 视图 | pivot 回原点、Size = 20、退出 2D 与正交，专治"Scene 视图卡住" | 只改视图 |
| 聚焦选中物体 | 等价于在 Scene 视图按 F | 只改视图 |
| 选中远处物体的根节点 | 找出离原点最远的物体，往上爬到"飞走的那个根节点"并选中 | 只选中 |
| 把选中物体整体搬到原点 | 用包围盒中心把整片区域平移到原点附近，保持子物体相对位置不变 | 改坐标（可 Ctrl+Z） |
| 把选中物体的缩放恢复成 1 | 支持多选；只把 localScale 带 0 分量的节点改成 1，UI 一律跳过 | 改缩放（可 Ctrl+Z） |

**用户的典型救援流程**：

1. `扫描异常物体`（会自动选中出问题的根节点）
2. `把选中物体的缩放恢复成1`
3. 还看不见就 `重置 Scene 视图`
4. 确认没问题后再 `Ctrl+S`

---

## 五、下一个 AI 必须注意的坑

1. **`JsonUtility` 对空对象 `{}` 的处理**：它不会给 null，而是给一个所有字段为默认值的对象。凡是「缺失就补默认值」的兜底，判断条件都要写成「是否全 0」，不能只判断 `null`。这套逻辑同样适用于 `pos` / `rot`（`"pos":{}` 会把物体放到原点，虽然可见但是错误位置）。

2. **`RectTransform` 必须跳过**：场景里 `HUDCanvas` 的 `RectTransform.localScale` 本来就是 `(0,0,0)`（历史遗留），如果把 UI 也一起"恢复成 1"，会破坏整个 HUD 的布局。`SceneHealth` 里已用 `t is RectTransform` 排除。

3. **父节点 scale 为 0 时，子物体的 `lossyScale` 也全是 0**。扫描时只能查 `localScale` 才能定位到「原因」，查 `lossyScale` 会刷屏且定位不到根。

4. **Scene 视图"卡住"的两种成因**要分清楚：
   - pivot 被拖到极远处（坐标算飞了）→ 用「重置 Scene 视图」或「把选中物体整体搬到原点」
   - 物体本身缩成点（scale 为 0）→ 用「把选中物体的缩放恢复成1」
   这两个症状表现几乎一样，先看 Hierarchy 里选中物体的 Inspector 数值再判断。

5. **用户偏好（必须遵守）**：
   - 中文交流，代码注释也用中文
   - 代码极简，不要多余的抽象和封装
   - 只改相关文件，不扩大改动范围
   - 用户是初学者，操作步骤要写到「点哪个菜单、按哪个键」这种颗粒度
   - 用户会自己挂组件、自己改 Inspector，AI 只负责写代码和给操作说明

6. **保存前必须让用户确认**。场景一旦保存，坏数据就落到磁盘上，`Ctrl+Z` 也救不回来了。AI 助手把一整批操作合并成了**一次** Undo 记录，所以一次 `Ctrl+Z` 就能整批撤销。

---

## 六、还没做的 / 待验证

- **AI 人设（prompt）里加一条「禁止给 scale 写 0」**：代码层已经兜底，prompt 里加是双保险，尚未实施。
- **用户尚未确认**：执行「把选中物体的缩放恢复成1」之后，新建的战斗区域是否正常显示。
- 用户正在搭的是一个**新的战斗区域**（Level4 系列），按之前的设计，根节点是 `Environment/Level4_New`，位置 `(80, 0, 19.42)`，子物体用相对这个根节点的局部坐标。

---

## 七、相关文件索引

| 文件 | 作用 |
|---|---|
| `Assets/Editor/AIAssistant/AIAssistantWindow.cs` | AI 助手窗口，含系统人设 `DefaultPrompt` |
| `Assets/Editor/AIAssistant/AIActionExecutor.cs` | JSON 指令解析与执行，本次修复 `ApplyTransform` |
| `Assets/Editor/AIAssistant/AITools.cs` | 工具循环（让模型先查场景再动手） |
| `Assets/Editor/AIAssistant/AIClient.cs` | HTTP 请求 |
| `Assets/Editor/SceneHealth.cs` | 本次新增的场景体检工具 |

---

## 八、给下一个 AI 的一句话

这次问题的教训是：**编辑器工具写「缺失值兜底」时，一定要考虑反序列化框架把"空对象"变成"全零对象"的情况**。判断 `!= null` 不够，得判断「值是否有意义」。修代码时顺手把 `pos` / `rot` 的同类兜底也检查一遍。
