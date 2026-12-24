using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LocalAIAssistant
{
    /// <summary>
    /// 编辑器内的 AI 助手面板（独立模块，不引用项目里任何业务脚本）。
    ///
    /// 三件事：
    ///   1. 对话：把问题 + 项目上下文发给大模型，答案显示在面板里；
    ///   2. 写代码：从回答里抠出 C# 代码块，一键存成 .cs 文件；
    ///   3. 改场景：模型返回 JSON 指令，确认后由解释器执行（可整批 Ctrl+Z 撤销）。
    ///
    /// 配置全部存 EditorPrefs（本机、当前用户），不写进工程，不会进 Git。
    /// </summary>
    public class AIAssistantWindow : EditorWindow
    {
        private const string PrefBaseUrl = "LocalAIAssistant.baseUrl";
        private const string PrefModel = "LocalAIAssistant.model";
        private const string PrefKey = "LocalAIAssistant.apiKey";
        private const string PrefPrompt = "LocalAIAssistant.systemPrompt";
        private const string PrefCtxSelection = "LocalAIAssistant.ctxSelection";
        private const string PrefCtxHierarchy = "LocalAIAssistant.ctxHierarchy";
        private const string PrefCtxConsole = "LocalAIAssistant.ctxConsole";
        private const string PrefMaxToolRounds = "LocalAIAssistant.maxToolRounds";

        /// <summary>本轮问答最多允许多少次工具往返（0 = 关掉工具循环）</summary>
        private int _maxToolRounds = 4;

        /// <summary>一轮问答最多累计这么多字符（估算 token，防止上下文越滚越贵）</summary>
        private const int MaxRoundChars = 40000;

        /// <summary>默认人设：规定澄清规则和两种输出格式，模型才不会乱猜</summary>
        private const string DefaultPrompt =
@"你是一名资深 Unity 客户端开发，回答用中文，代码用 C#，注释用中文，只给必要代码。

规则零（先查，再问，最后才动手）：
- 坐标未知、物体名不确定是否存在或有重名、一句话有两种以上合理解释时：
  先按下面的工具说明查场景；查完还有歧义，就【只输出文字提问】，不要输出 json，也不要输出代码。
- 指令要改动或删除场景里已有的结构时，直接提问，不要猜。
- 提问一次最多两条，并给出一个默认方案，用户回「按默认」就能继续。
- 纯新建、纯改名、纯启用或禁用、坐标已明确给出的，直接给 json，不要多问。

规则一：当用户要求【操作场景 / 搭场景 / 改物体】时，
只输出一个 json 代码块，不要输出任何解释文字，格式为 {""actions"":[...]}。
每条指令必须有 op 字段，值只能是下面列出的英文指令名之一：
1) create_primitive  type(Cube/Sphere/Cylinder/Plane/Capsule/Quad) name pos{x,y,z} rot{x,y,z} scale{x,y,z} parent
2) create_empty      name pos parent
3) set_transform     target pos rot scale（只写要改的项）
4) add_component     target component(类名，如 Rigidbody、BoxCollider)
5) rename            target name
6) activate / deactivate  target
7) delete            target
8) select            target
正确结构示例（指令名必须放在 op 的值里，绝对不要写成 {""create_empty"":{...}} 这种嵌套）：
{""actions"":[{""op"":""create_empty"",""name"":""Group"",""pos"":{""x"":0,""y"":0,""z"":0},""parent"":""Environment""},{""op"":""create_primitive"",""type"":""Cube"",""name"":""Box"",""pos"":{""x"":0,""y"":0.5,""z"":0},""rot"":{""x"":0,""y"":0,""z"":0},""scale"":{""x"":1,""y"":1,""z"":1},""parent"":""Group""}]}
坐标用场景清单里的真实数值自己算，父物体名字必须是同批指令里创建过的或场景里已存在的。

规则二：当用户要求【写脚本 / 讲原理】时正常回答，
需要给脚本时用一个 csharp 代码块，一个类一个文件，不要引入第三方库。";

        private class Entry
        {
            public string role;    // user / assistant / tool（tool 只用于显示工具调用记录）
            public string content;
        }

        private readonly List<Entry> _chat = new List<Entry>();
        private readonly List<string> _recentLogs = new List<string>();

        private string _baseUrl;
        private string _model;
        private string _apiKey;
        private string _systemPrompt;
        private bool _ctxSelection, _ctxHierarchy, _ctxConsole;

        private string _input = "";
        private string _status = "";
        private bool _showSettings = true;
        private bool _showHelp;

        private Vector2 _scroll;
        private bool _scrollToBottom;

        private List<AIAction> _pendingActions = new List<AIAction>();
        private List<string> _pendingCode = new List<string>();

        /// <summary>本轮问答的消息链（含工具往返结果），工具循环就靠它滚下去</summary>
        private List<ChatMessage> _round;
        private int _toolRounds;

        [MenuItem("Tools/AI 助手 %#a")]
        public static void Open()
        {
            var w = GetWindow<AIAssistantWindow>("AI 助手");
            w.minSize = new Vector2(560, 620);
            w.Show();
        }

        // ==================== 生命周期 ====================

        private void OnEnable()
        {
            _baseUrl = EditorPrefs.GetString(PrefBaseUrl, "https://api.deepseek.com/v1");
            _model = EditorPrefs.GetString(PrefModel, "deepseek-chat");
            _apiKey = EditorPrefs.GetString(PrefKey, "");
            _systemPrompt = EditorPrefs.GetString(PrefPrompt, DefaultPrompt);
            _ctxSelection = EditorPrefs.GetBool(PrefCtxSelection, true);
            _ctxHierarchy = EditorPrefs.GetBool(PrefCtxHierarchy, true);
            _ctxConsole = EditorPrefs.GetBool(PrefCtxConsole, true);
            _maxToolRounds = EditorPrefs.GetInt(PrefMaxToolRounds, 4);

            Application.logMessageReceived += OnLogReceived;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= OnLogReceived;
            SavePrefs();
        }

        private void OnLogReceived(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Warning) return;

            _recentLogs.Add($"[{type}] {condition}");
            if (_recentLogs.Count > 8) _recentLogs.RemoveAt(0);
            Repaint();
        }

        private void SavePrefs()
        {
            EditorPrefs.SetString(PrefBaseUrl, _baseUrl ?? "");
            EditorPrefs.SetString(PrefModel, _model ?? "");
            EditorPrefs.SetString(PrefKey, _apiKey ?? "");
            EditorPrefs.SetString(PrefPrompt, _systemPrompt ?? DefaultPrompt);
            EditorPrefs.SetBool(PrefCtxSelection, _ctxSelection);
            EditorPrefs.SetBool(PrefCtxHierarchy, _ctxHierarchy);
            EditorPrefs.SetBool(PrefCtxConsole, _ctxConsole);
            EditorPrefs.SetInt(PrefMaxToolRounds, _maxToolRounds);
        }

        // ==================== 界面 ====================

        private void OnGUI()
        {
            // Ctrl/Cmd + Enter 发送
            var e = Event.current;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                && (e.control || e.command))
            {
                e.Use();
                Send();
            }

            DrawSettings();
            DrawHelp();
            DrawChat();
            DrawComposer();
            DrawPending();
        }

        private void DrawSettings()
        {
            _showSettings = EditorGUILayout.Foldout(_showSettings, "① 接口配置（只存本机，不进 Git）", true);
            if (!_showSettings) return;

            EditorGUILayout.BeginVertical("box");

            _baseUrl = EditorGUILayout.TextField("Base URL", _baseUrl);
            _model = EditorGUILayout.TextField("模型名", _model);
            _apiKey = EditorGUILayout.PasswordField("API Key", _apiKey);

            EditorGUILayout.LabelField("System Prompt（人设 + 输出格式约定）");
            _systemPrompt = EditorGUILayout.TextArea(_systemPrompt, GUILayout.MinHeight(90));

            using (new EditorGUILayout.HorizontalScope())
            {
                _ctxSelection = EditorGUILayout.ToggleLeft("带选中物体", _ctxSelection, GUILayout.Width(110));
                _ctxHierarchy = EditorGUILayout.ToggleLeft("带场景物体坐标", _ctxHierarchy, GUILayout.Width(130));
                _ctxConsole = EditorGUILayout.ToggleLeft("带 Console 报错", _ctxConsole, GUILayout.Width(140));
            }

            // 工具循环轮数：0 = 关闭（不注入工具说明书，省 token）
            _maxToolRounds = EditorGUILayout.IntSlider(
                new GUIContent("工具循环上限", "模型可以「查场景 → 看结果 → 再查」的往返次数。0 表示关闭。每多一轮就多一次请求费用。"),
                _maxToolRounds, 0, 8);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("保存配置"))
                {
                    SavePrefs();
                    _status = "配置已保存。";
                }
                if (GUILayout.Button("恢复默认人设", GUILayout.Width(110)))
                {
                    _systemPrompt = DefaultPrompt;
                    EditorPrefs.SetString(PrefPrompt, _systemPrompt);
                    _status = "人设已恢复默认，含「拿不准先问」规则。";
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawHelp()
        {
            _showHelp = EditorGUILayout.Foldout(_showHelp, "② 常用厂商地址（复制粘贴即可）", true);
            if (!_showHelp) return;

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.HelpBox(
                "DeepSeek   https://api.deepseek.com/v1        模型 deepseek-chat\n" +
                "通义千问   https://dashscope.aliyuncs.com/compatible-mode/v1   模型 qwen-plus\n" +
                "智谱 GLM   https://open.bigmodel.cn/api/paas/v4   模型 glm-4-plus\n" +
                "Kimi       https://api.moonshot.cn/v1         模型 moonshot-v1-8k\n" +
                "OpenAI     https://api.openai.com/v1          模型 gpt-4o-mini",
                MessageType.None);
            EditorGUILayout.HelpBox(
                "想让 AI 搭场景就说：「在当前场景里用 Cube 搭 5 根石柱围一圈，半径 6，每根高 4」。\n" +
                "想让它写脚本就说：「写一个按 E 键开门、门旋转 90 度的脚本」。\n" +
                "工具循环开着时，它会先查场景真实坐标再动手（日志里显示为「工具」）。\n" +
                "场景指令执行前可以预览，执行后按一次 Ctrl+Z 可整批撤销。",
                MessageType.Info);
            EditorGUILayout.EndVertical();
        }

        private void DrawChat()
        {
            EditorGUILayout.BeginVertical("box", GUILayout.ExpandHeight(true));

            if (_chat.Count == 0)
                EditorGUILayout.HelpBox("先在下面输入问题或指令。第一次用请先填好①里的 Base URL、模型名、API Key。",
                    MessageType.Info);

            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));

            float width = Mathf.Max(120f, position.width - 60f);
            float totalHeight = 0f;

            foreach (var entry in _chat)
            {
                bool isUser = entry.role == "user";
                string label = isUser ? "我" : entry.role == "tool" ? "工具" : "AI";
                EditorGUILayout.LabelField(label, EditorStyles.boldLabel);

                float h = EditorStyles.wordWrappedLabel.CalcHeight(new GUIContent(entry.content), width);
                EditorGUILayout.SelectableLabel(entry.content, EditorStyles.wordWrappedLabel, GUILayout.Height(h));

                float used = 18f + h + 8f;
                totalHeight += used;
                EditorGUILayout.Space(4);
            }

            EditorGUILayout.EndScrollView();

            if (_scrollToBottom)
            {
                _scroll.y = Mathf.Max(0f, totalHeight);
                _scrollToBottom = false;
                Repaint();
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawComposer()
        {
            EditorGUILayout.LabelField("问题 / 指令（Ctrl+Enter 发送）", EditorStyles.boldLabel);
            _input = EditorGUILayout.TextArea(_input, GUILayout.MinHeight(56));

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginDisabledGroup(AIClient.IsBusy);
                if (GUILayout.Button(AIClient.IsBusy ? "请求中…" : "发送", GUILayout.Height(26)))
                    Send();
                EditorGUI.EndDisabledGroup();

                if (GUILayout.Button("清空对话", GUILayout.Height(26), GUILayout.Width(80)))
                {
                    _chat.Clear();
                    _pendingActions.Clear();
                    _pendingCode.Clear();
                    _round = null;
                    _toolRounds = 0;
                    _status = "";
                }
            }

            if (!string.IsNullOrEmpty(_status))
            {
                bool bad = _status.StartsWith("!", StringComparison.Ordinal);
                EditorGUILayout.HelpBox(_status, bad ? MessageType.Warning : MessageType.Info);
            }
        }

        /// <summary>展示上一轮解析出来的「待执行指令」和「待保存代码」</summary>
        private void DrawPending()
        {
            if (_pendingCode.Count > 0)
            {
                EditorGUILayout.BeginVertical("box");
                EditorGUILayout.LabelField($"AI 返回了 {_pendingCode.Count} 段 C# 代码", EditorStyles.boldLabel);

                for (int i = 0; i < _pendingCode.Count; i++)
                {
                    int index = i;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField($"代码 {i + 1}：class {GuessClassName(_pendingCode[i])}", GUILayout.Width(240));
                        if (GUILayout.Button("写入脚本…", GUILayout.Width(90)))
                            WriteCode(_pendingCode[index]);
                        if (GUILayout.Button("复制", GUILayout.Width(50)))
                        {
                            EditorGUIUtility.systemCopyBuffer = _pendingCode[index];
                            _status = "代码已复制到剪贴板。";
                        }
                    }
                }
                EditorGUILayout.EndVertical();
            }

            if (_pendingActions.Count > 0)
            {
                EditorGUILayout.BeginVertical("box");
                EditorGUILayout.LabelField($"AI 返回了 {_pendingActions.Count} 条场景指令", EditorStyles.boldLabel);

                var sb = new StringBuilder();
                foreach (var a in _pendingActions)
                    sb.AppendLine("· " + Describe(a));

                EditorGUILayout.HelpBox(sb.ToString().TrimEnd(), MessageType.None);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("执行（可 Ctrl+Z 撤销）", GUILayout.Height(26)))
                    {
                        _status = AIActionExecutor.Execute(_pendingActions);
                        _pendingActions.Clear();
                        SceneView.RepaintAll();
                    }
                    if (GUILayout.Button("丢弃", GUILayout.Width(60), GUILayout.Height(26)))
                        _pendingActions.Clear();
                }
                EditorGUILayout.EndVertical();
            }
        }

        // ==================== 发送 / 收结果 ====================

        private void Send()
        {
            if (AIClient.IsBusy) return;
            if (string.IsNullOrWhiteSpace(_input)) return;

            string question = _input.Trim();
            _input = "";
            _chat.Add(new Entry { role = "user", content = question });
            _status = "请求中…（模型有点慢，等一会儿）";
            _scrollToBottom = true;

            _round = new List<ChatMessage> { new ChatMessage("system", BuildSystemPrompt()) };

            // 只带最近 8 条历史，避免上下文过长导致费用暴涨或超限。
            // 工具调用记录只给眼睛看，不回灌给模型（结果已经在 _round 里了）。
            int start = Mathf.Max(0, _chat.Count - 8);
            for (int i = start; i < _chat.Count; i++)
            {
                if (_chat[i].role == "tool") continue;
                _round.Add(new ChatMessage(_chat[i].role, _chat[i].content));
            }

            _toolRounds = 0;
            RequestOnce();
        }

        /// <summary>发一次请求。工具循环就是靠它一轮一轮接着发。</summary>
        private void RequestOnce()
        {
            if (this == null || _round == null) return;

            // 保险：整轮上下文太长就停手，不让它滚成天价账单
            if (RoundChars() > MaxRoundChars)
            {
                _status = $"!本轮上下文估算已超过 {MaxRoundChars} 字符，为防止费用失控已停止工具调用。把问题拆小一点再问。";
                Repaint();
                return;
            }

            AIClient.Send(_baseUrl, _apiKey, _model, _round, OnReply, OnFail);
        }

        private int RoundChars()
        {
            int n = 0;
            foreach (var m in _round)
                if (m != null && m.content != null) n += m.content.Length;
            return n;
        }

        private void OnReply(string reply)
        {
            if (this == null) return; // 面板已被关掉，别再往死对象里写数据

            _chat.Add(new Entry { role = "assistant", content = reply });
            _scrollToBottom = true;

            // 先看它是不是在要工具：是就查完再问一轮，不是才解析 actions / 代码
            ToolRequest call;
            if (_round != null && AITools.TryParse(reply, out call))
            {
                if (_toolRounds < _maxToolRounds)
                {
                    _toolRounds++;
                    string result = AITools.Run(call, _recentLogs);
                    _chat.Add(new Entry
                    {
                        role = "tool",
                        content = $"[第 {_toolRounds} 轮] {AITools.Describe(call)} →\n{result}"
                    });

                    // 回灌：它那句话 + 工具结果，都塞进消息链，下一轮它才看得见
                    _round.Add(new ChatMessage("assistant", reply));
                    _round.Add(new ChatMessage("user", "（插件自动返回的工具结果，不是用户说的）\n" + result));

                    _status = $"第 {_toolRounds}/{_maxToolRounds} 轮工具查询：{AITools.Describe(call)}";
                    _scrollToBottom = true;
                    Repaint();
                    RequestOnce();
                    return;
                }

                // 到上限了：不再查，但下面仍然按 actions 解析，它可能已经给了可执行指令
                _chat.Add(new Entry
                {
                    role = "tool",
                    content = _maxToolRounds > 0
                        ? $"[工具循环已达上限 {_maxToolRounds} 轮，停止继续查询]"
                        : "[工具循环已关闭（上限为 0）]"
                });
            }

            _pendingCode = ExtractBlocks(reply, "csharp");
            _pendingCode.AddRange(ExtractBlocks(reply, "cs"));

            string json = ExtractJson(reply);
            _pendingActions = string.IsNullOrEmpty(json)
                ? new List<AIAction>()
                : AIActionExecutor.Parse(json);

            // 解析出 0 条 = 模型没按约定的字段名写，把原文打到 Console 方便排查
            if (!string.IsNullOrEmpty(json) && _pendingActions.Count == 0)
                Debug.LogWarning("[AI 助手] JSON 解析出 0 条指令，原文如下：\n" + json);

            if (_pendingActions.Count > 0)
                _status = $"已解析 {_pendingActions.Count} 条场景指令，确认无误后点「执行」。";
            else if (!string.IsNullOrEmpty(json))
                _status = "!模型给的 JSON 字段对不上（解析出 0 条），原文已打印到 Console，复制给我看。";
            else if (_pendingCode.Count > 0)
                _status = "已解析到 C# 代码，点「写入脚本」存成文件后再回 Unity 编译。";
            else if (_toolRounds >= _maxToolRounds && _maxToolRounds > 0)
                _status = "工具轮数已用完，这一轮没有可执行指令。把问题说得更具体一点再问。";
            else
                _status = "";

            Repaint();
        }

        private void OnFail(string error)
        {
            if (this == null) return;

            _chat.Add(new Entry { role = "assistant", content = "请求失败：\n" + error });
            _status = "!" + error;
            _scrollToBottom = true;
            Repaint();
        }

        // ==================== 上下文拼装 ====================

        private string BuildSystemPrompt()
        {
            var sb = new StringBuilder(_systemPrompt);

            sb.AppendLine();
            if (_maxToolRounds > 0) sb.AppendLine(AITools.Spec);
            sb.AppendLine($"Unity 版本：{Application.unityVersion}；当前场景：{SceneManager.GetActiveScene().name}");

            if (_ctxSelection)
            {
                var selected = Selection.gameObjects;
                sb.AppendLine(selected != null && selected.Length > 0 ? "当前选中物体：" : "当前没有选中物体。");
                if (selected != null)
                {
                    foreach (var go in selected)
                    {
                        if (go == null || !go.scene.IsValid()) continue;
                        var t = go.transform;
                        sb.AppendLine($"- {GetPath(go)}  pos={t.position}  rot={t.eulerAngles}  scale={t.localScale}");
                    }
                }
            }

            if (_ctxHierarchy)
            {
                AppendSceneObjects(sb);
            }

            if (_ctxConsole && _recentLogs.Count > 0)
            {
                sb.AppendLine("最近的 Console 报错/警告（供参考，未要求就不要主动改）：");
                foreach (var log in _recentLogs) sb.AppendLine("- " + log);
            }

            return sb.ToString();
        }

        /// <summary>
        /// 列出场景物体的名字和世界坐标。模型只有拿到真实数值，
        /// 「放在雕像旁边」这种相对位置才不会瞎猜。
        /// 超过上限就截断，避免 prompt 太长把费用和延迟拉满。
        /// </summary>
        private static void AppendSceneObjects(StringBuilder sb)
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return;

            const int max = 80;
            int count = 0;

            sb.AppendLine("场景物体（名字 世界坐标）：");
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (count >= max)
                    {
                        sb.AppendLine($"- ……还有更多未列出（上限 {max} 个）");
                        return;
                    }
                    Vector3 p = t.position;
                    sb.AppendLine($"- {t.name} ({p.x:0.##}, {p.y:0.##}, {p.z:0.##})");
                    count++;
                }
            }
        }

        private static string GetPath(GameObject go)
        {
            var sb = new StringBuilder(go.name);
            var t = go.transform.parent;
            while (t != null)
            {
                sb.Insert(0, t.name + "/");
                t = t.parent;
            }
            return sb.ToString();
        }

        // ==================== 解析工具 ====================

        /// <summary>从 ```lang 代码块里抽内容</summary>
        private static List<string> ExtractBlocks(string text, string lang)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(text)) return list;

            string open = "```" + lang;
            int cursor = 0;

            while (true)
            {
                int start = text.IndexOf(open, cursor, StringComparison.OrdinalIgnoreCase);
                if (start < 0) break;

                // 语言标记必须完整：否则搜 "```cs" 会命中 "```csharp" 造成重复解析
                int afterTag = start + open.Length;
                if (afterTag < text.Length && text[afterTag] != '\n' && text[afterTag] != '\r')
                {
                    cursor = start + 3;
                    continue;
                }

                int bodyStart = text.IndexOf('\n', start);
                if (bodyStart < 0) break;

                int end = text.IndexOf("```", bodyStart + 1, StringComparison.Ordinal);
                if (end < 0) break;

                string body = text.Substring(bodyStart + 1, end - bodyStart - 1).Trim();
                if (body.Length > 0) list.Add(body);
                cursor = end + 3;
            }

            return list;
        }

        /// <summary>
        /// 找场景指令 JSON：优先取 ```json 块；模型不听话直接吐裸 JSON 时兜底截取。
        /// 工具请求的 json 块要排除掉，否则会被误当成 actions 报「字段对不上」。
        /// </summary>
        private static string ExtractJson(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;

            foreach (var b in ExtractBlocks(text, "json"))
            {
                bool isToolCall = b.IndexOf("\"tool\"", StringComparison.Ordinal) >= 0
                               && b.IndexOf("\"op\"", StringComparison.Ordinal) < 0
                               && b.IndexOf("\"actions\"", StringComparison.Ordinal) < 0;
                if (!isToolCall) return b;
            }

            string trimmed = text.Trim();
            if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.IndexOf("\"op\"", StringComparison.Ordinal) >= 0)
                return trimmed;

            if (trimmed.StartsWith("{", StringComparison.Ordinal) && trimmed.IndexOf("\"op\"", StringComparison.Ordinal) >= 0)
                return trimmed;

            return null;
        }

        private static string GuessClassName(string code)
        {
            var m = Regex.Match(code, @"\bclass\s+([A-Za-z_]\w*)");
            return m.Success ? m.Groups[1].Value : "AIGenerated";
        }

        private void WriteCode(string code)
        {
            string defaultName = GuessClassName(code) + ".cs";
            string path = EditorUtility.SaveFilePanelInProject("保存 AI 生成的脚本", defaultName, "cs",
                "建议放在 Assets/Scripts 或你自己的模块目录下");

            if (string.IsNullOrEmpty(path)) return;

            System.IO.File.WriteAllText(path, code, new UTF8Encoding(false));
            AssetDatabase.Refresh();

            _status = "已写入 " + path + "，等 Unity 编译完再看 Console。";
        }

        private static string Describe(AIAction a)
        {
            if (a == null) return "（空指令，将跳过）";

            switch (a.op)
            {
                case "create_primitive":
                    // type 上可能是基本体名字，也可能被模型写成了指令名，预览时只显示认得出来的那个
                    string kind = Enum.TryParse(a.type, true, out PrimitiveType pt) ? a.type
                                : Enum.TryParse(a.name, true, out pt) ? a.name : "Cube";
                    return $"创建 {kind} 名为 {a.name}" + (string.IsNullOrEmpty(a.parent) ? "" : $"（父：{a.parent}）");
                case "create_empty":
                    return $"创建空物体 {a.name}" + (string.IsNullOrEmpty(a.parent) ? "" : $"（父：{a.parent}）");
                case "set_transform":
                    return $"修改 {a.target} 的位置/旋转/缩放";
                case "add_component":
                    return $"给 {a.target} 挂 {a.component}";
                case "rename":
                    return $"把 {a.target} 改名为 {a.name}";
                case "activate":
                    return $"激活 {a.target}";
                case "deactivate":
                    return $"隐藏 {a.target}";
                case "delete":
                    return $"删除 {a.target}";
                case "select":
                    return $"选中 {a.target}";
                default:
                    return $"未知指令 {a.op}";
            }
        }
    }
}
