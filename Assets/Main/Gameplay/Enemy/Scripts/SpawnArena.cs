using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 刷怪点：玩家靠近后按 F（或勾选自动触发）刷一波敌人。
/// 全部击杀后判定胜利，显示完成提示并慢慢淡出。
/// </summary>
[AddComponentMenu("RPG/Enemy/Spawn Arena")]
public class SpawnArena : MonoBehaviour
{
    private enum State { Idle, Fighting, Cleared }

    [Header("刷怪配置")]
    [Tooltip("敌人预制体（从 Project 面板拖预制体，不要拖场景里的实例）")]
    [SerializeField] private GameObject enemyPrefab;
    [Tooltip("一波刷几只")]
    [SerializeField] private int enemyCount = 3;
    [Tooltip("以本物体为中心随机散布的半径（米）")]
    [SerializeField] private float spawnRadius = 4f;

    [Header("触发方式")]
    [Tooltip("玩家进入该距离内才能触发")]
    [SerializeField] private float activateRadius = 3f;
    [Tooltip("勾选 = 靠近自动开始；不勾 = 靠近后按 F")]
    [SerializeField] private bool autoTrigger = false;
    [SerializeField] private KeyCode activateKey = KeyCode.F;

    [Header("UI 提示（可选，留空不显示）")]
    [Tooltip("拖一个 Canvas 下的 TextMeshPro 文字")]
    [SerializeField] private TMP_Text promptLabel;
    [Tooltip("淡入淡出时长（秒）")]
    [SerializeField] private float fadeDuration = 0.4f;
    [Tooltip("胜利提示停留多久后淡出（秒）")]
    [SerializeField] private float winHoldDuration = 2f;

    [Header("颜色反馈（可选）")]
    [Tooltip("拖用来变色的那个 Renderer，例如圆球的 Mesh Renderer")]
    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private Color idleColor = new Color(0.16f, 0.70f, 0.55f);
    [SerializeField] private Color fightingColor = new Color(0.85f, 0.25f, 0.20f);
    [SerializeField] private Color clearedColor = new Color(0.35f, 0.75f, 1f);

    private State _state = State.Idle;
    private Transform _player;
    private readonly List<EnemyHealth> _alive = new List<EnemyHealth>();
    private MaterialPropertyBlock _mpb;
    private bool _playerInRange;
    private Coroutine _promptRoutine;

    // 找玩家的节流：找不到就每 0.5 秒再试一次，找到后就不再查
    private float _nextPlayerSearchTime;
    private bool _warnedNoPlayer;

    void Start()
    {
        SetColor(idleColor);
        HidePromptImmediate();
        TryFindPlayer();
    }

    /// <summary>
    /// 取玩家。单机时场景里一直有 Player，第一次就能拿到；
    /// 联机时玩家是 NetworkManager 在 StartHost 之后才生成的，
    /// 进场景那一刻还没有，所以要等它出现再拿，不能只在 Start 里查一次。
    /// </summary>
    private bool TryFindPlayer()
    {
        if (_player != null) return true;

        // 节流，避免没玩家时每帧都做一次全场景查找
        if (Time.unscaledTime < _nextPlayerSearchTime) return false;
        _nextPlayerSearchTime = Time.unscaledTime + 0.5f;

        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            _player = p.transform;
            return true;
        }

        // 只警告一次，避免刷屏
        if (!_warnedNoPlayer)
        {
            _warnedNoPlayer = true;
            Debug.LogWarning("[SpawnArena] 暂时找不到 Tag 为 Player 的物体，会继续等待。", this);
        }
        return false;
    }

    void Update()
    {
        if (_state == State.Cleared) return;

        if (_state == State.Idle)
        {
            bool inRange = IsPlayerInRange();

            if (inRange != _playerInRange)
            {
                _playerInRange = inRange;
                // 自动触发模式不需要按键提示
                if (inRange && !autoTrigger) ShowPrompt($"[{activateKey}] 召唤怪物");
                else HidePrompt();
            }

            if (inRange && (autoTrigger || Input.GetKeyDown(activateKey)))
                StartWave();
            return;
        }

        // Fighting：每帧轮询存活列表，清掉已死亡的敌人。
        // 这里就是「赢」的判定：列表清空 = 场上没有活着的怪了。
        // 不订阅 OnDied，避免对象池复用时重复订阅。
        for (int i = _alive.Count - 1; i >= 0; i--)
        {
            if (_alive[i] == null || !_alive[i].IsAlive)
                _alive.RemoveAt(i);
        }

        if (_alive.Count == 0)
            Clear();
    }

    private bool IsPlayerInRange()
    {
        if (!TryFindPlayer()) return false;
        return (_player.position - transform.position).sqrMagnitude
               <= activateRadius * activateRadius;
    }

    private void StartWave()
    {
        if (enemyPrefab == null || PoolManager.Instance == null)
        {
            Debug.LogWarning("[SpawnArena] 缺少敌人预制体，或场景里没有 PoolManager。", this);
            return;
        }

        _state = State.Fighting;
        _playerInRange = false;
        HidePrompt();
        SetColor(fightingColor);

        for (int i = 0; i < enemyCount; i++)
        {
            Vector3 offset = Random.insideUnitSphere * spawnRadius;
            offset.y = 0f; // 只在水平面散布，避免刷在空中
            GameObject go = PoolManager.Instance.Spawn(
                enemyPrefab, transform.position + offset, Quaternion.identity);
            if (go == null) continue;

            var hp = go.GetComponent<EnemyHealth>();
            if (hp != null) _alive.Add(hp);
        }

        // 一只都没刷出来就直接算完成，避免卡死
        if (_alive.Count == 0) Clear();
    }

    private void Clear()
    {
        _state = State.Cleared;
        SetColor(clearedColor);
        StartCoroutine(ClearRoutine());
    }

    private IEnumerator ClearRoutine()
    {
        ShowPrompt("挑战完成！");
        yield return new WaitForSeconds(winHoldDuration);
        HidePrompt();
    }

    // ---------- UI 提示淡入淡出 ----------

    private void ShowPrompt(string text)
    {
        if (promptLabel == null) return;
        promptLabel.text = text;
        promptLabel.gameObject.SetActive(true);
        FadePrompt(1f);
    }

    private void HidePrompt()
    {
        if (promptLabel == null) return;
        FadePrompt(0f);
    }

    private void HidePromptImmediate()
    {
        if (promptLabel == null) return;
        promptLabel.alpha = 0f;
        promptLabel.gameObject.SetActive(false);
    }

    private void FadePrompt(float targetAlpha)
    {
        if (_promptRoutine != null) StopCoroutine(_promptRoutine);
        _promptRoutine = StartCoroutine(FadePromptRoutine(targetAlpha));
    }

    private IEnumerator FadePromptRoutine(float targetAlpha)
    {
        float startAlpha = promptLabel.alpha;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            promptLabel.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / fadeDuration);
            yield return null;
        }

        promptLabel.alpha = targetAlpha;
        if (targetAlpha <= 0f) promptLabel.gameObject.SetActive(false);
        _promptRoutine = null;
    }

    private void SetColor(Color c)
    {
        if (targetRenderer == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        targetRenderer.GetPropertyBlock(_mpb);
        _mpb.SetColor("_BaseColor", c); // URP Lit
        _mpb.SetColor("_Color", c);     // 内置 Standard 兜底
        targetRenderer.SetPropertyBlock(_mpb);
    }
}