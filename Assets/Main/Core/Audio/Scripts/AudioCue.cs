using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// 音效事件资产：一个 cue = 一组可随机选取的 clip + 音量/音高范围。
///
/// 用法：
///   1. Project 右键 → Create → RPG → Audio → Audio Cue；
///   2. 把若干 clip 拖进 Clips（多个则随机挑一个，让重复音不呆板）；
///   3. 业务代码里 cue.PlayAt(transform.position) 或 cue.Play2D()。
///
/// 好处：改音效只换资产里的 clip，业务代码一行不动。
/// </summary>
[CreateAssetMenu(fileName = "AudioCue", menuName = "RPG/Audio/Audio Cue")]
public class AudioCue : ScriptableObject
{
    [Header("音频（多个则随机选一个）")]
    [SerializeField] private AudioClip[] clips;

    [Header("随机范围")]
    [SerializeField] private Vector2 volumeRange = new Vector2(0.9f, 1.1f);
    [SerializeField] private Vector2 pitchRange = new Vector2(0.95f, 1.05f);

    [Header("空间")]
    [Tooltip("0 = 2D（到处一样响），1 = 3D（随距离衰减）")]
    [Range(0f, 1f)] [SerializeField] private float spatialBlend = 1f;

    [Header("输出分组（留空则用 AudioManager 的默认 SFX 组）")]
    [SerializeField] private AudioMixerGroup mixerGroup;

    public AudioClip[] Clips => clips;
    public Vector2 VolumeRange => volumeRange;
    public Vector2 PitchRange => pitchRange;
    public float SpatialBlend => spatialBlend;
    public AudioMixerGroup MixerGroup => mixerGroup;

    /// <summary>在某个世界坐标播放 3D 音效。</summary>
    public void PlayAt(Vector3 position)
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlaySfx(this, position);
    }

    /// <summary>播放 2D 音效（UI 类，不受距离影响）。</summary>
    public void Play2D()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlaySfx(this, Vector3.zero, true);
    }
}
