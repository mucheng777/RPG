using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 按钮点击音：挂在任意 Button 上，点击时播一次 2D 音效。
/// 不用改 UIManager，也不用给每个按钮写代码。
/// </summary>
[RequireComponent(typeof(Button))]
[AddComponentMenu("RPG/Audio/UI Button Sound")]
public class UIButtonSound : MonoBehaviour
{
    [SerializeField] private AudioCue clickCue;

    void Awake()
    {
        GetComponent<Button>().onClick.AddListener(PlayClick);
    }

    private void PlayClick()
    {
        clickCue?.Play2D();
    }
}
