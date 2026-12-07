using UnityEngine;
using UnityEngine.UI;
using TMPro;

/*
 * The Settings popup, opened by the settings (gear) button in the HUD
 *   Music slider       - background music and radio previews
 *   Sound slider       - clicks, coins, chest, game mode 2 sounds, etc.
 *   Vibration toggle   - phone buzz on purchases and when you get hit in game mode 2
 *   Close button
 * Every change is saved straight away
*/

public class SettingsPopup : MonoBehaviour
{
    public static SettingsPopup main { get; private set; }

    [Header("Parts")]
    [Tooltip("The popup panel itself (switched on and off).")]
    [SerializeField] private GameObject root;
    [SerializeField] private Button closeButton;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider soundSlider;
    [SerializeField] private Toggle hapticsToggle;

    [Header("Optional")]
    [Tooltip("Shows the music volume as a %, e.g. \"80%\".")]
    [SerializeField] private TMP_Text musicValueText;
    [Tooltip("Shows the sound volume as a %.")]
    [SerializeField] private TMP_Text soundValueText;
    [Tooltip("The whole vibration row. Hidden on devices that can't vibrate (PC, Editor).")]
    [SerializeField] private GameObject hapticsRow;
    [Tooltip("Shows the game's version from Player Settings, e.g. \"Version 1.0\".")]
    [SerializeField] private TMP_Text versionText;

    public bool IsOpen => root != null && root.activeSelf;

    private void Awake()
    {
        main = this;

        closeButton.onClick.AddListener(Close);

        musicSlider.minValue = 0f;
        musicSlider.maxValue = 1f;
        soundSlider.minValue = 0f;
        soundSlider.maxValue = 1f;

        musicSlider.onValueChanged.AddListener(v => { GameSettings.MusicVolume = v; ShowPercents(); });
        soundSlider.onValueChanged.AddListener(v => { GameSettings.SoundVolume = v; ShowPercents(); });
        hapticsToggle.onValueChanged.AddListener(on =>
        {
            GameSettings.Haptics = on;
            if (on) GameSettings.Vibrate(); // A little buzz so the player feels it's on
        });

        if (hapticsRow != null) hapticsRow.SetActive(Application.isMobilePlatform);
        if (versionText != null) versionText.text = $"Version {Application.version}";

        root.SetActive(false);
    }

    private void OnDestroy()
    {
        if (main == this) main = null;
    }

    public void Open()
    {
        // Show the saved values without triggering the "changed" code above
        musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
        soundSlider.SetValueWithoutNotify(GameSettings.SoundVolume);
        hapticsToggle.SetIsOnWithoutNotify(GameSettings.Haptics);
        ShowPercents();

        root.SetActive(true);
    }

    public void Close()
    {
        root.SetActive(false);
    }

    private void ShowPercents()
    {
        if (musicValueText != null) musicValueText.text = $"{Mathf.RoundToInt(musicSlider.value * 100f)}%";
        if (soundValueText != null) soundValueText.text = $"{Mathf.RoundToInt(soundSlider.value * 100f)}%";
    }
}