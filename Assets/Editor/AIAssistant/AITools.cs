using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LocalAIAssistant
{
    /// <summary>模型请求的一次工具调用</summary>
    [Serializable]
    public class ToolRequest
    {
        public string tool;
        public ToolArgs args;
    }

    [Serializable]
    public class ToolArgs
    {
        public string name;    // inspect 用
        public string filter;  // list_objects 用
    }

    /// <summary>
    /// 给模型用的只读工具：只查场景，不改场景。
    ///
    /// 只读是刻意的——查错了没有副作用，改场景仍然必须走 actions 那一步人工确认。
    /// 每次返回都截断，防止一条工具结果把上下文（也就是 token 费用）撑爆。
    /// </summary>
    public static class AITools
    {
        /// <summary>单次工具结果最多这么长，超了截断</summary>
        public const int MaxResultChars = 2000;

        /// <summary>拼进 system prompt 的工具说明书（工具循环关掉时不注入，省 token）</summary>
        public const string Spec =
@"工具（只读，用来查场景真实数据；不要凭空猜坐标）：
需要物体坐标、组件、选中状态时，先请求工具。一次只请求一个，只输出一个 json 代码块：
{""tool"":""工具名"",""args"":{""name"":""Player""}}
可用工具：
1) list_objects  参数 filter（名字关键字，可空）→ 匹配物体的名字 + 世界坐标，最多 40 条
2) inspect       参数 name（物体名）→ 路径、坐标、旋转、缩放、父物体、组件列表、激活状态
3) selection     无参数 → 编辑器里当前选中的物体
4) console       无参数 → 最近几条 Console 报错
拿到结果后继续：再查一个、给 actions、或者直接回答。查完仍不确定的就按规则零提问。";

        private static readonly Regex JsonBlock = new Regex(@"```json\s*([\s\S]*?)```", RegexOptions.IgnoreCase);

        /// <summary>从模型回复里识别工具请求；不是工具请求就返回 false</summary>
        public static bool TryParse(string reply, out ToolRequest request)
        {
            request = null;
            if (string.IsNullOrEmpty(reply)) return false;

            foreach (Match m in JsonBlock.Matches(reply))
            {
                var r = Deserialize(m.Groups[1].Value);
                if (r != null) { request = r; return true; }
            }

            // 模型不写代码块、整段直接是 json 的情况
            string t = reply.Trim();
            if (t.StartsWith("{", StringComparison.Ordinal) && t.IndexOf("\"tool\"", StringComparison.Ordinal) >= 0)
            {
                var r = Deserialize(t);
                if (r != null) { request = r; return true; }
            }

            return false;
        }

        private static ToolRequest Deserialize(string json)
        {
            try
            {
                var r = JsonUtility.FromJson<ToolRequest>(json);
                if (r == null || string.IsNullOrEmpty(r.tool)) return null;
                if (string.Equals(r.tool, "none", StringComparison.OrdinalIgnoreCase)) return null;
                return r;
            }
            catch
            {
                return null; // 不是工具 JSON（比如 actions），当没看见
            }
        }

        /// <summary>执行一次工具调用，返回给模型看的文本结果</summary>
        public static string Run(ToolRequest req, IList<string> recentLogs)
        {
            string tool = (req.tool ?? "").Trim().ToLowerInvariant();

            switch (tool)
            {
                case "list_objects": return Truncate(ListObjects(req.args != null ? req.args.filter : null));
                case "inspect":      return Truncate(Inspect(req.args != null ? req.args.name : null));
                case "selection":    return Truncate(SelectionInfo());
                case "console":      return Truncate(ConsoleInfo(recentLogs));
                default:
                    return $"失败：没有这个工具 {req.tool}。可用的是 list_objects / inspect / selection / console。";
            }
        }

        /// <summary>面板上显示用的一行摘要</summary>
        public static string Describe(ToolRequest req)
        {
            if (req == null) return "工具";
            string arg = req.args != null ? (string.IsNullOrEmpty(req.args.name) ? req.args.filter : req.args.name) : null;
            return string.IsNullOrEmpty(arg) ? req.tool : $"{req.tool}({arg})";
        }

        // ==================== 具体工具 ====================

        private static string ListObjects(string filter)
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return "没有打开的场景。";

            const int max = 40;
            var sb = new StringBuilder();
            int matched = 0, listed = 0;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!string.IsNullOrEmpty(filter) &&
                        t.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;

                    matched++;
                    if (listed >= max) continue;

                    sb.AppendLine($"{t.name} {Fmt(t.position)}");
                    listed++;
                }
            }

            if (matched == 0) return string.IsNullOrEmpty(filter)
                ? "场景里没有物体。"
                : $"没有名字包含「{filter}」的物体。";

            if (matched > listed)
                sb.AppendLine($"（共 {matched} 个匹配，只列前 {listed} 个，加 filter 可以缩小范围）");

            return sb.ToString();
        }

        private static string Inspect(string name)
        {
            if (string.IsNullOrEmpty(name)) return "inspect 需要提供 args.name（物体名）。";

            var go = AIActionExecutor.FindTarget(name);
            if (go == null) return $"场景里没有叫「{name}」的物体。";

            var t = go.transform;
            var sb = new StringBuilder();
            sb.AppendLine($"路径：{AIActionExecutor.PathOf(go)}");
            sb.AppendLine($"自身激活：{go.activeSelf}；Hierarchy 中是否生效：{go.activeInHierarchy}");
            sb.AppendLine($"世界坐标 {Fmt(t.position)}  旋转 {Fmt(t.eulerAngles)}  缩放 {Fmt(t.localScale)}");
            sb.AppendLine($"父物体：{(t.parent != null ? t.parent.name : "（根节点）")}；子物体数：{t.childCount}");

            var comps = go.GetComponents<Component>();
            var names = new List<string>();
            foreach (var c in comps)
                if (c != null) names.Add(c.GetType().Name);
            sb.AppendLine("组件：" + string.Join("、", names));

            return sb.ToString();
        }

        private static string SelectionInfo()
        {
            var sel = Selection.gameObjects;
            if (sel == null || sel.Length == 0) return "当前没有选中物体。";

            var sb = new StringBuilder();
            foreach (var go in sel)
            {
                if (go == null) continue;
                var t = go.transform;
                sb.AppendLine($"{AIActionExecutor.PathOf(go)}  坐标 {Fmt(t.position)}  旋转 {Fmt(t.eulerAngles)}  缩放 {Fmt(t.localScale)}");
            }
            return sb.ToString();
        }

        private static string ConsoleInfo(IList<string> logs)
        {
            if (logs == null || logs.Count == 0) return "最近没有报错或警告。";

            var sb = new StringBuilder();
            foreach (var l in logs) sb.AppendLine(l);
            return sb.ToString();
        }

        private static string Fmt(Vector3 v) => $"({v.x:0.##}, {v.y:0.##}, {v.z:0.##})";

        private static string Truncate(string s)
        {
            if (string.IsNullOrEmpty(s)) return "(空)";
            return s.Length <= MaxResultChars ? s : s.Substring(0, MaxResultChars) + "\n…(已截断)";
        }
    }
}
