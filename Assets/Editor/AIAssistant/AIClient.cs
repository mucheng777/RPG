using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace LocalAIAssistant
{
    /// <summary>
    /// 一条对话消息（OpenAI 兼容格式）。
    /// role 只有三种：system（设定）/ user（我）/ assistant（AI）。
    /// </summary>
    [Serializable]
    public class ChatMessage
    {
        public string role;
        public string content;

        public ChatMessage() { }

        public ChatMessage(string role, string content)
        {
            this.role = role;
            this.content = content;
        }
    }

    [Serializable]
    internal class ChatRequest
    {
        public string model;
        public List<ChatMessage> messages;
        public float temperature = 0.2f;
        public bool stream = false;
    }

    [Serializable]
    internal class ChatChoice
    {
        public ChatMessage message;
    }

    [Serializable]
    internal class ChatError
    {
        public string message;
    }

    [Serializable]
    internal class ChatResponse
    {
        public ChatChoice[] choices;
        public ChatError error;
    }

    /// <summary>
    /// OpenAI 兼容的 Chat Completions 客户端（只在编辑器里跑，不进包体）。
    ///
    /// 之所以能一套代码通吃 DeepSeek / 通义 / 智谱 / Kimi / OpenAI：
    /// 它们都实现了同一个 /chat/completions 协议，只换 BaseUrl + 模型名即可。
    ///
    /// 不用协程：EditorWindow 不是 MonoBehaviour，没法 StartCoroutine，
    /// 所以用 EditorApplication.update 轮询 UnityWebRequest 的完成状态。
    /// </summary>
    public static class AIClient
    {
        /// <summary>是否有请求正在进行（UI 用它锁按钮，避免并发请求）</summary>
        public static bool IsBusy { get; private set; }

        public static void Send(string baseUrl, string apiKey, string model,
                                List<ChatMessage> messages,
                                Action<string> onSuccess, Action<string> onError)
        {
            if (IsBusy)
            {
                onError?.Invoke("上一次请求还没结束。");
                return;
            }
            if (string.IsNullOrEmpty(apiKey))
            {
                onError?.Invoke("请先填写 API Key（在面板①里）。");
                return;
            }
            if (string.IsNullOrEmpty(baseUrl))
            {
                onError?.Invoke("请先填写 Base URL（在面板①里）。");
                return;
            }

            var body = new ChatRequest { model = model, messages = messages };

            var web = new UnityWebRequest(BuildUrl(baseUrl), "POST");
            web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
            web.downloadHandler = new DownloadHandlerBuffer();
            web.SetRequestHeader("Content-Type", "application/json");
            web.SetRequestHeader("Authorization", "Bearer " + apiKey);
            web.timeout = 180; // 大模型偶尔很慢，给足 3 分钟

            var op = web.SendWebRequest();
            IsBusy = true;

            EditorApplication.CallbackFunction tick = null;
            tick = () =>
            {
                if (!op.isDone) return;

                EditorApplication.update -= tick;
                IsBusy = false;

                string raw = web.downloadHandler != null ? web.downloadHandler.text : "";

                if (web.result != UnityWebRequest.Result.Success)
                {
                    string hint = web.responseCode == 401 ? "（API Key 不对或已失效）"
                                : web.responseCode == 404 ? "（Base URL 路径不对，检查是否少了 /v1）"
                                : web.responseCode == 0 ? "（网络不通或被拦截）"
                                : "";
                    onError?.Invoke($"HTTP {web.responseCode} {hint}\n{Truncate(raw, 600)}");
                    web.Dispose();
                    return;
                }

                ChatResponse resp = null;
                try
                {
                    resp = JsonUtility.FromJson<ChatResponse>(raw);
                }
                catch (Exception e)
                {
                    onError?.Invoke("返回内容解析失败：" + e.Message + "\n" + Truncate(raw, 600));
                    web.Dispose();
                    return;
                }

                if (resp != null && resp.error != null && !string.IsNullOrEmpty(resp.error.message))
                {
                    onError?.Invoke("接口返回错误：" + resp.error.message);
                    web.Dispose();
                    return;
                }

                if (resp == null || resp.choices == null || resp.choices.Length == 0
                    || resp.choices[0] == null || resp.choices[0].message == null)
                {
                    onError?.Invoke("返回里没有内容：\n" + Truncate(raw, 600));
                    web.Dispose();
                    return;
                }

                string content = resp.choices[0].message.content ?? "";
                web.Dispose();
                onSuccess?.Invoke(content);
            };
            EditorApplication.update += tick;
        }

        /// <summary>
        /// 拼接请求地址。
        /// 用户可能填 https://api.deepseek.com 也可能填 https://api.deepseek.com/v1，
        /// 也可能直接粘了完整地址，这里统一兜住。
        /// </summary>
        private static string BuildUrl(string baseUrl)
        {
            string u = (baseUrl ?? "").Trim().TrimEnd('/');
            if (u.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) return u;
            return u + "/chat/completions";
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= max ? s : s.Substring(0, max) + "\n…(已截断)";
        }
    }
}
