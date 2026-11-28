using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// 全局音频管理器：BGM 交叉淡入淡出 + 环境音 + 音效池 + AudioMixer 快照。
///
/// 挂在场景里的 Manager 物体下（与 PoolManager / GameManager 同级）即可。
/// 业务代码不要直接碰 AudioSource，统一走 AudioCue：
///   cue.PlayAt(worldPos);   // 3D 音效（随距离衰减）
///   cue.Play2D();           // UI 音效（到处一样响）
///
/// 为什么需要这一层：
///   1. 一个 AudioSource 同时只能播一个 clip，连击/爆炸会互相打断 → 音效池；
///   2. 手动切 BGM 会硬切 → 双 Source 交叉淡入淡出；
///   3. 音量要分组控制（BGM / SFX / UI）→ AudioMixer + 快照。
///
/// 可选依赖：AudioMixer 留空时分组与快照失效，但播放仍正常，不会报错。
/// </summary>
[DefaultExecutionOrder(-50)]
[AddComponentMenu("RPG/Audio/Audio Manager")]
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("混音器（留空也能播，只是没有分组/快照）")]
    [SerializeField] private AudioMixer mixer;
    [SerializeField] private AudioMixerGroup bgmGroup;
    [SerializeField] private AudioMixerGroup sfxGroup;
    [SerializeField] private AudioMixerGroup ambientGroup;

    [Header("BGM（按游戏状态自动切换）")]
    [SerializeField] private AudioClip menuBgm;
    [SerializeField] private AudioClip battleBgm;
    [Tooltip("交叉淡入淡出时长（秒）")]
    [Min(0f)] [SerializeField] private float crossfadeTime = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float bgmVolume = 0.6f;

    [Header("环境音（循环）")]
    [SerializeField] private AudioClip ambientClip;
    [Range(0f, 1f)] [SerializeField] private float ambientVolume = 0.35f;

    [Header("音效池")]
    [Tooltip("同时可播放的音效数量，连击/爆炸密集时调大")]
    [Min(1)] [SerializeField] private int sfxPoolSize = 10;

    [Header("快照（AudioMixer 里创建的同名快照）")]
    [SerializeField] private string menuSnapshot = "Menu";
    [SerializeField] private string battleSnapshot = "Battle";
    [Min(0f)] [SerializeField] private float snapshotTransition = 0.5f;

    private AudioSource _bgmA;
    private AudioSource _bgmB;
    private AudioSource _activeBgm;
    private AudioSource _ambient;
    private readonly List<AudioSource> _sfxPool = new List<AudioSource>();
    private int _sfxCursor;
    private Coroutine _crossfadeRoutine;
    private GameManager _game;

    void Awake()
    {
        // 单例守卫：重复实例销毁，避免两套 BGM 同时响
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[AudioManager] 场景中存在多个 AudioManager，已销毁重复实例。", this);
            Destroy(gameObject);
            return;
        }
        Instance = this;
        CreateSources();
    }

    void Start()
    {
        // BGM 跟随流程状态；GameManager 在 -100 执行，此处能安全拿到实例
        _game = GameManager.Instance;
        if (_game != null) _game.OnStateChanged += HandleStateChanged;

        bool menu = _game == null || _game.State != GameState.Playing;
        PlayMenuOrBattle(menu);

        if (ambientClip != null)
        {
            _ambient.clip = ambientClip;
            _ambient.loop = true;
            _ambient.volume = ambientVolume;
            _ambient.Play();
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_game != null) _game.OnStateChanged -= HandleStateChanged;
    }

    // ==================== 对外 API ====================

    /// <summary>播一次音效：从池里取空闲的 AudioSource，不打断其它正在播的音效。</summary>
    public void PlaySfx(AudioCue cue, Vector3 position, bool force2D = false)
    {
        if (cue == null || cue.Clips == null || cue.Clips.Length == 0) return;

        AudioSource src = GetFreeSfxSource();
        if (src == null) return;

        src.transform.position = position;
        src.spatialBlend = force2D ? 0f : cue.SpatialBlend;
        src.volume = Random.Range(cue.VolumeRange.x, cue.VolumeRange.y);
        src.pitch = Random.Range(cue.PitchRange.x, cue.PitchRange.y);
        src.outputAudioMixerGroup = cue.MixerGroup != null ? cue.MixerGroup : sfxGroup;
        src.PlayOneShot(cue.Clips[Random.Range(0, cue.Clips.Length)]);
    }

    /// <summary>切换 AudioMixer 快照（如 Menu / Battle）。没建 Mixer 时安全跳过。</summary>
    public void SetSnapshot(string snapshotName)
    {
        if (mixer == null || string.IsNullOrEmpty(snapshotName)) return;
        AudioMixerSnapshot snapshot = mixer.FindSnapshot(snapshotName);
        if (snapshot != null) snapshot.TransitionTo(snapshotTransition);
    }

    /// <summary>
    /// 设置音量（0~1），供设置面板滑条调用。
    /// exposedParam 是 Mixer 里暴露的参数名（如 "BGMVolume"）。
    /// </summary>
    public void SetVolume(string exposedParam, float value01)
    {
        if (mixer == null || string.IsNullOrEmpty(exposedParam)) return;
        float db = value01 <= 0.0001f ? -80f : Mathf.Log10(value01) * 20f;
        mixer.SetFloat(exposedParam, db);
        PlayerPrefs.SetFloat(exposedParam, value01);
    }

    // ==================== 内部实现 ====================

    private void HandleStateChanged(GameState previous, GameState next)
    {
        // 暂停不切 BGM：GameManager 已用 AudioListener.pause 冻结声音，恢复时自动续播
        if (next == GameState.MainMenu || next == GameState.PlayerDead)
            PlayMenuOrBattle(true);
        else if (next == GameState.Playing)
            PlayMenuOrBattle(false);
    }

    private void PlayMenuOrBattle(bool menu)
    {
        AudioClip clip = menu ? menuBgm : battleBgm;
        if (clip == null) return;

        // 同一首已在播：只切快照，不重新起播
        if (_activeBgm.clip == clip && _activeBgm.isPlaying)
        {
            SetSnapshot(menu ? menuSnapshot : battleSnapshot);
            return;
        }

        AudioSource next = _activeBgm == _bgmA ? _bgmB : _bgmA;
        if (_crossfadeRoutine != null) StopCoroutine(_crossfadeRoutine);
        _crossfadeRoutine = StartCoroutine(Crossfade(_activeBgm, next, clip, menu));
        _activeBgm = next;
    }

    /// <summary>两个 BGM Source 交叉淡入淡出，避免切歌硬切。</summary>
    private IEnumerator Crossfade(AudioSource from, AudioSource to, AudioClip clip, bool menu)
    {
        to.clip = clip;
        to.loop = true;
        to.volume = 0f;
        to.Play();

        float fromStart = from.volume;
        float t = 0f;
        while (t < crossfadeTime)
        {
            t += Time.unscaledDeltaTime; // 用未缩放时间：暂停/顿帧时淡变也稳定
            float k = crossfadeTime <= 0f ? 1f : Mathf.Clamp01(t / crossfadeTime);
            to.volume = Mathf.Lerp(0f, bgmVolume, k);
            from.volume = Mathf.Lerp(fromStart, 0f, k);
            yield return null;
        }

        from.Stop();
        from.volume = 0f;
        to.volume = bgmVolume;
        _crossfadeRoutine = null;

        SetSnapshot(menu ? menuSnapshot : battleSnapshot);
    }

    private void CreateSources()
    {
        _bgmA = CreateSource("BGM A", true, bgmGroup);
        _bgmB = CreateSource("BGM B", true, bgmGroup);
        _activeBgm = _bgmA;
        _ambient = CreateSource("Ambient", true, ambientGroup);

        _sfxPool.Clear();
        for (int i = 0; i < sfxPoolSize; i++)
            _sfxPool.Add(CreateSource($"SFX {i}", false, sfxGroup));
    }

    private AudioSource CreateSource(string sourceName, bool loop, AudioMixerGroup group)
    {
        var go = new GameObject(sourceName);
        go.transform.SetParent(transform, false);

        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        src.volume = 0f;
        src.outputAudioMixerGroup = group;
        return src;
    }

    private AudioSource GetFreeSfxSource()
    {
        if (_sfxPool.Count == 0) return null;

        for (int i = 0; i < _sfxPool.Count; i++)
        {
            if (!_sfxPool[i].isPlaying) return _sfxPool[i];
        }

        // 全部在播：轮询覆盖最早的那个，比直接丢掉新音效更不容易被听出来
        AudioSource src = _sfxPool[_sfxCursor];
        _sfxCursor = (_sfxCursor + 1) % _sfxPool.Count;
        return src;
    }
}
