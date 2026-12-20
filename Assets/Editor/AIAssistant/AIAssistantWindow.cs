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

        /// <summary>默认人设：规定两种输出格式，模型才不会乱答</summary>
        private const string DefaultPrompt =
@"你是一名资深 Unity 客户端开发，回答用中文，代码用 C#，注释用中文，只给必要代码。

规则一：当用户要求【操作场景 / 搭场景 / 改物体】时，
只输出一个 json 代码块，不要输出任何解释文字，格式为 {""actions"":[...]}。
可用指令：
1) create_primitive 字段 type(Cube/Sphere/Cylinder/Plane/Capsule/Quad) name pos{x,y,z} rot{x,y,z} scale{x,y,z} parent
2) create_empty     字段 name pos parent
3) set_transform    字段 target pos rot scale（只写要改的项）
4) add_component    字段 target component(类名，如 Rigidbody、BoxCollider)
5) rename           字段 target name
6) activate / deactivate  字段 target
7) delete           字段 target
8) select           字段 target
坐标用场景真实数值，父物体名字必须是同批指令里创建过的或场景里已存在的。

规则二：当用户要求【写脚本 / 讲原理】时正常回答，
需要给脚本时用一个 csharp 代码块，一个类一个文件，不要引入第三方库。";

        private class Entry
        {
            public string role;    // user / assistant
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
                _ctxHierarchy = EditorGUILayout.ToggleLeft("带场景根节点", _ctxHierarchy, GUILayout.Width(130));
                _ctxConsole = EditorGUILayout.ToggleLeft("带 Console 报错", _ctxConsole, GUILayout.Width(140));
            }

            if (GUILayout.Button("保存配置"))
            {
                SavePrefs();
                _status = "配置已保存。";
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
                EditorGUILayout.LabelField(isUser ? "我" : "AI", EditorStyles.boldLabel);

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

            var messages = new List<ChatMessage> { new ChatMessage("system", BuildSystemPrompt()) };

            // 只带最近 8 条，避免上下文过长导致费用暴涨或超限
            int start = Mathf.Max(0, _chat.Count - 8);
            for (int i = start; i < _chat.Count; i++)
                messages.Add(new ChatMessage(_chat[i].role, _chat[i].content));

            AIClient.Send(_baseUrl, _apiKey, _model, messages, OnReply, OnFail);
        }

        private void OnReply(string reply)
        {
            if (this == null) return; // 面板已被关掉，别再往死对象里写数据

            _chat.Add(new Entry { role = "assistant", content = reply });
            _scrollToBottom = true;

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
                var roots = AIActionExecutor.RootNames();
                sb.AppendLine("场景根节点：" + (roots.Count > 0 ? string.Join("、", roots) : "（空）"));
            }

            if (_ctxConsole && _recentLogs.Count > 0)
            {
                sb.AppendLine("最近的 Console 报错/警告（供参考，未要求就不要主动改）：");
                foreach (var log in _recentLogs) sb.AppendLine("- " + log);
            }

            return sb.ToString();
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
        /// </summary>
        private static string ExtractJson(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;

            var blocks = ExtractBlocks(text, "json");
            if (blocks.Count > 0) return blocks[0];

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
