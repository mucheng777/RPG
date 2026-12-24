using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace LocalAIAssistant
{
    /// <summary>
    /// 三维向量。用字段而不是数组，是因为 Unity 的 JsonUtility 不支持
    /// "pos":[0,1,0] 这种数组写法，只认 {"x":0,"y":1,"z":0}。
    /// </summary>
    [Serializable]
    public class ActionVector3
    {
        public float x, y, z;

        public Vector3 ToVector3() => new Vector3(x, y, z);
    }

    /// <summary>
    /// 一条场景操作指令。字段全平铺，缺哪个就不改哪个。
    /// </summary>
    [Serializable]
    public class AIAction
    {
        public string op;        // 指令类型，见 AIActionExecutor.Apply 的 switch
        public string type;      // create_primitive 用：Cube / Sphere / ...
        public string name;      // 创建或改名时的名字
        public string target;    // 操作对象（按名字查找）
        public string component; // add_component 用：组件类名
        public string parent;    // 挂到哪个父物体下
        public ActionVector3 pos;
        public ActionVector3 rot;
        public ActionVector3 scale;

        // 下面几个是兼容字段：模型常把 op 写成 action/command，把 pos 写成 position
        public string action;
        public string command;
        public ActionVector3 position;
        public ActionVector3 rotation;
    }

    [Serializable]
    internal class ActionWrapper
    {
        public List<AIAction> actions;
    }

    /// <summary>
    /// 场景指令解释器（白名单模式）。
    ///
    /// 安全设计：模型只能产出上表里的 9 种 op，不认识的直接拒绝，
    /// 绝不会执行模型生成的任意 C# 代码；每条指令都走 Undo 记录，
    /// 一整批指令合并成一次撤销，按一次 Ctrl+Z 全部回滚。
    /// </summary>
    public static class AIActionExecutor
    {
        /// <summary>把模型返回的 JSON 文本解析成指令列表（容忍外面带不带花括号）</summary>
        public static List<AIAction> Parse(string json)
        {
            var result = new List<AIAction>();
            if (string.IsNullOrWhiteSpace(json)) return result;

            string text = json.Trim();

            // 兼容三种写法：[{...}]、{"actions":[{...}]}
            if (text.StartsWith("[", StringComparison.Ordinal))
                text = "{\"actions\":" + text + "}";

            text = FlattenNestedActions(text);
            text = NormalizeVectors(text);
            try
            {
                var wrapper = JsonUtility.FromJson<ActionWrapper>(text);
                if (wrapper == null || wrapper.actions == null) return result;

                foreach (var a in wrapper.actions)
                {
                    if (a == null) continue;

                    if (a.pos == null) a.pos = a.position;
                    if (a.rot == null) a.rot = a.rotation;

                    // 模型常把指令名写到别的字段里：哪个字段的值正好是已知指令名，就拿它当 op
                    if (!IsKnownOp(a.op))
                        a.op = FirstKnownOp(a.action, a.command, a.op, a.type, a.name, a.target, a.component);

                    if (!string.IsNullOrEmpty(a.op)) result.Add(a);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[AI 助手] 指令 JSON 解析失败：" + e.Message + "\n原文：" + json);
            }

            return result;
        }

        /// <summary>
        /// 把坐标数组 [x,y,z] 转成 {"x":..,"y":..,"z":..}。
        /// JsonUtility 不支持数组塞进对象字段，而模型十有八九会写成数组。
        /// </summary>
        private static string NormalizeVectors(string json)
        {
            return Regex.Replace(json,
                "\"(pos|position|rot|rotation|scale)\"\\s*:\\s*\\[\\s*(-?[\\d.]+)\\s*,\\s*(-?[\\d.]+)\\s*,\\s*(-?[\\d.]+)\\s*\\]",
                "\"$1\":{\"x\":$2,\"y\":$3,\"z\":$4}");
        }

        /// <summary>
        /// 模型爱把指令名当成 key 写成 {"create_empty":{"name":..,"pos":..}}，
        /// 这种嵌套结构 JsonUtility 一个字段都读不出来（会解析成 0 条指令）。
        /// 这里把它掰平成 {"op":"create_empty","name":..,"pos":..}，内层那对花括号一起去掉。
        /// 平铺写法本身不含 "指令名":{ 这种形态，所以不会被误伤。
        /// </summary>
        private static string FlattenNestedActions(string text)
        {
            foreach (string op in KnownOps)
            {
                string key = "\"" + op + "\"";
                int searchFrom = 0;

                while (true)
                {
                    int keyAt = text.IndexOf(key, searchFrom, StringComparison.Ordinal);
                    if (keyAt < 0) break;

                    int afterKey = keyAt + key.Length;

                    // key 后面必须紧跟冒号才算"指令名当 key"；
                    // 否则可能是别的字段的值（比如 "name":"select"），跳过
                    int i = afterKey;
                    while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
                    if (i >= text.Length || text[i] != ':')
                    {
                        searchFrom = afterKey;
                        continue;
                    }

                    i++;
                    while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
                    if (i >= text.Length || text[i] != '{')
                    {
                        searchFrom = afterKey;
                        continue;
                    }

                    int open = i;
                    int close = FindMatchingBrace(text, open);
                    if (close < 0) break;

                    string inner = text.Substring(open + 1, close - open - 1).Trim();
                    string replacement = "\"op\":" + key + (inner.Length > 0 ? "," + inner : "");

                    text = text.Substring(0, keyAt) + replacement + text.Substring(close + 1);
                    searchFrom = keyAt + replacement.Length;
                }
            }

            return text;
        }

        /// <summary>从 openIndex 处的 '{' 找到与它配对的 '}' 下标，找不到返回 -1</summary>
        private static int FindMatchingBrace(string s, int openIndex)
        {
            int depth = 0;
            for (int i = openIndex; i < s.Length; i++)
            {
                if (s[i] == '{') depth++;
                else if (s[i] == '}')
                {
                    depth--;
                    if (depth == 0) return i;
                }
            }
            return -1;
        }

        /// <summary>支持的指令名（与 Apply 的 switch 一一对应）</summary>
        private static readonly string[] KnownOps =
        {
            "create_primitive", "create_empty", "set_transform", "add_component",
            "rename", "activate", "deactivate", "delete", "select"
        };

        private static bool IsKnownOp(string v)
        {
            if (string.IsNullOrEmpty(v)) return false;
            foreach (var k in KnownOps)
                if (string.Equals(k, v, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>从若干字段里找出第一个值为已知指令名的字段</summary>
        private static string FirstKnownOp(params string[] values)
        {
            foreach (var v in values)
                if (IsKnownOp(v)) return v;
            return null;
        }

        /// <summary>执行一批指令，返回给用户看的执行报告</summary>
        public static string Execute(List<AIAction> actions)
        {
            if (actions == null || actions.Count == 0) return "没有可执行的指令。";

            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("AI 场景操作");

            var sb = new StringBuilder();
            int ok = 0, fail = 0;

            foreach (var a in actions)
            {
                if (a == null || string.IsNullOrEmpty(a.op))
                {
                    fail++;
                    sb.AppendLine("· 跳过：空指令");
                    continue;
                }

                try
                {
                    string msg = Apply(a);
                    if (msg.StartsWith("成功", StringComparison.Ordinal)) ok++;
                    else fail++;
                    sb.AppendLine("· " + msg);
                }
                catch (Exception e)
                {
                    fail++;
                    sb.AppendLine($"· 失败：{a.op} 执行异常 — {e.Message}");
                }
            }

            Undo.CollapseUndoOperations(undoGroup);
            sb.Insert(0, $"执行完毕：成功 {ok} 条，失败 {fail} 条（按一次 Ctrl+Z 可整批撤销）\n");
            return sb.ToString();
        }

        private static string Apply(AIAction a)
        {
            switch (a.op)
            {
                case "create_primitive":
                {
                    // type 上是基本体名字最好；模型把指令名写进 type 时，退而用 name，再不行给 Cube
                    if (!Enum.TryParse(a.type, true, out PrimitiveType pt) &&
                        !Enum.TryParse(a.name, true, out pt))
                        pt = PrimitiveType.Cube;

                    var go = GameObject.CreatePrimitive(pt);
                    Undo.RegisterCreatedObjectUndo(go, "AI 创建物体");
                    go.name = string.IsNullOrEmpty(a.name) || IsKnownOp(a.name) ? pt.ToString() : a.name;
                    ApplyTransform(go, a, true);
                    BindParent(go, a.parent);
                    return $"成功：创建 {go.name}（{pt}）";
                }

                case "create_empty":
                {
                    var go = new GameObject(string.IsNullOrEmpty(a.name) ? "Empty" : a.name);
                    Undo.RegisterCreatedObjectUndo(go, "AI 创建空物体");
                    ApplyTransform(go, a, false);
                    BindParent(go, a.parent);
                    return $"成功：创建空物体 {go.name}";
                }

                case "set_transform":
                {
                    var go = FindTarget(a.target);
                    if (go == null) return $"失败：找不到物体 {a.target}";
                    ApplyTransform(go, a, false);
                    return $"成功：修改 {go.name} 的 Transform";
                }

                case "add_component":
                {
                    var go = FindTarget(a.target);
                    if (go == null) return $"失败：找不到物体 {a.target}";

                    Type t = FindComponentType(a.component);
                    if (t == null) return $"失败：找不到组件类型 {a.component}";

                    Undo.AddComponent(go, t);
                    return $"成功：给 {go.name} 挂上 {t.Name}";
                }

                case "rename":
                {
                    var go = FindTarget(a.target);
                    if (go == null) return $"失败：找不到物体 {a.target}";
                    if (string.IsNullOrEmpty(a.name)) return "失败：新名字为空";

                    Undo.RecordObject(go, "AI 改名字");
                    go.name = a.name;
                    return $"成功：把 {a.target} 改名为 {a.name}";
                }

                case "activate":
                {
                    var go = FindTarget(a.target);
                    if (go == null) return $"失败：找不到物体 {a.target}";
                    Undo.RecordObject(go, "AI 激活物体");
                    go.SetActive(true);
                    return $"成功：激活 {go.name}";
                }

                case "deactivate":
                {
                    var go = FindTarget(a.target);
                    if (go == null) return $"失败：找不到物体 {a.target}";
                    Undo.RecordObject(go, "AI 隐藏物体");
                    go.SetActive(false);
                    return $"成功：隐藏 {go.name}";
                }

                case "delete":
                {
                    var go = FindTarget(a.target);
                    if (go == null) return $"失败：找不到物体 {a.target}";
                    string n = go.name;
                    Undo.DestroyObjectImmediate(go);
                    return $"成功：删除 {n}";
                }

                case "select":
                {
                    var go = FindTarget(a.target);
                    if (go == null) return $"失败：找不到物体 {a.target}";
                    Selection.activeGameObject = go;
                    return $"成功：选中 {go.name}";
                }

                default:
                    return $"失败：不支持的指令 {a.op}";
            }
        }

        /// <summary>改 Transform。useDefaultWhenMissing=true 时缺失字段按 0 处理（新建物体用）</summary>
        private static void ApplyTransform(GameObject go, AIAction a, bool useDefaultWhenMissing)
        {
            Undo.RecordObject(go.transform, "AI 修改 Transform");

            if (a.pos != null) go.transform.position = a.pos.ToVector3();
            else if (useDefaultWhenMissing) go.transform.position = Vector3.zero;

            if (a.rot != null) go.transform.rotation = Quaternion.Euler(a.rot.ToVector3());
            else if (useDefaultWhenMissing) go.transform.rotation = Quaternion.identity;

            // 注意：模型给出 "scale":{} 这种空对象时，JsonUtility 会解析成一个
            // 非空但 x/y/z 全是 0 的对象，如果直接赋值，物体就被缩成看不见的一个点了。
            // 缩放 0 对建场景没有任何意义（想隐藏应该用 deactivate），所以一律当成"没给"。
            if (a.scale != null && !IsZeroScale(a.scale)) go.transform.localScale = a.scale.ToVector3();
            else if (useDefaultWhenMissing) go.transform.localScale = Vector3.one;
        }

        /// <summary>三个分量都是 0（或近似 0）的缩放</summary>
        private static bool IsZeroScale(ActionVector3 v)
        {
            return Mathf.Abs(v.x) < 1e-5f && Mathf.Abs(v.y) < 1e-5f && Mathf.Abs(v.z) < 1e-5f;
        }

        private static void BindParent(GameObject go, string parentName)
        {
            if (string.IsNullOrEmpty(parentName)) return;

            var parent = FindTarget(parentName);
            if (parent == null)
            {
                Debug.LogWarning($"[AI 助手] 找不到父物体 {parentName}，{go.name} 保留在根节点。");
                return;
            }
            Undo.SetTransformParent(go.transform, parent.transform, "AI 设置父物体");
        }

        /// <summary>
        /// 按名字找场景物体（包含未激活的）。
        /// 不用 GameObject.Find：它找不到隐藏物体，而搭场景时隐藏节点很常见。
        /// </summary>
        internal static GameObject FindTarget(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;

            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (go == null) continue;
                if (go.name != name) continue;
                if (!go.scene.IsValid()) continue;                  // 排除预制体资产
                if (EditorUtility.IsPersistent(go)) continue;        // 排除 Project 面板里的资源
                return go;
            }
            return null;
        }

        /// <summary>
        /// 按类名找组件类型（Rigidbody / BoxCollider / 你自己的脚本名都行）。
        /// 扫描当前已加载的程序集，命中 Component 子类即返回。
        /// </summary>
        private static Type FindComponentType(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;

            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); }
                catch { continue; } // 有些程序集会抛 ReflectionTypeLoadException，跳过即可

                foreach (var t in types)
                {
                    if (!string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!typeof(Component).IsAssignableFrom(t)) continue;
                    return t;
                }
            }
            return null;
        }

        /// <summary>物体的层级路径，如 Environment/Camp/Tent</summary>
        internal static string PathOf(GameObject go)
        {
            if (go == null) return "";
            var sb = new StringBuilder(go.name);
            var t = go.transform.parent;
            while (t != null)
            {
                sb.Insert(0, t.name + "/");
                t = t.parent;
            }
            return sb.ToString();
        }
    }
}
