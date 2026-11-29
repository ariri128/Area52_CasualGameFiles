using UnityEngine;
using TMPro;
using UnityEngine.UI;

/*
 * Switches between game mode 2's panels: Start Game, Alien Selection, the game itself, Pause, and Game End
 * Goes on the GameMode2 object in the GameMode2 scene
 * Every time the player comes into the scene (from the UFO button), it opens on the Start Game panel
 * v1 (step 3): the Start Game panel. The other panel slots are filled in by later steps - empty slots are skipped
*/

public class GameMode2Menu : MonoBehaviour
{
    public enum Panel { Start, Selection, Game, Pause, End }

    [Header("Panels (later steps fill in the rest)")]
    [SerializeField] private GameObject startPanel;
    [SerializeField] private GameObject selectionPanel;
    [SerializeField] private GameObject gamePanel;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject endPanel;

    [Header("Start Game panel")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text highScoreText;
    [SerializeField] private Button startButton;
    [SerializeField] private Button exitButton;

    [Header("Text")]
    [Tooltip("The game mode's name, shown at the top of the Start Game panel.")]
    [SerializeField] private string title = "Furniture Dodge";
    [Tooltip("{0} is replaced by the high score in whole seconds.")]
    [SerializeField] private string highScoreFormat = "High Score: {0} secs";

    public Panel Current { get; private set; }

    private void Awake()
    {
        startButton.onClick.AddListener(OnStartPressed);
        exitButton.onClick.AddListener(OnExitPressed);
    }

    // SceneFlow switches the scene's objects on every time the player comes in
    private void OnEnable()
    {
        Show(Panel.Start);
    }

    public void Show(Panel panel)
    {
        Current = panel;

        SetShown(startPanel, panel == Panel.Start);
        SetShown(selectionPanel, panel == Panel.Selection);
        SetShown(pausePanel, panel == Panel.Pause);
        SetShown(endPanel, panel == Panel.End);
        // The game's HUD (hearts, pause button) stays up behind the Pause and Game End panels
        SetShown(gamePanel, panel == Panel.Game || panel == Panel.Pause || panel == Panel.End);

        if (panel == Panel.Start) RefreshStartPanel();
    }

    private static void SetShown(GameObject target, bool shown)
    {
        if (target != null && target.activeSelf != shown) target.SetActive(shown);
    }

    private void RefreshStartPanel()
    {
        if (titleText != null) titleText.text = title;

        float best = GameMode2Stats.main != null ? GameMode2Stats.main.HighScore : 0f;
        if (highScoreText != null) highScoreText.text = string.Format(highScoreFormat, Mathf.FloorToInt(best));
    }

    private void OnStartPressed()
    {
        if (selectionPanel == null)
        {
            Debug.Log("GameMode2Menu: the Alien Selection panel comes in step 4.", this);
            return;
        }
        Show(Panel.Selection);
    }

    private void OnExitPressed()
    {
        if (SceneFlow.main != null) SceneFlow.main.ReturnToApartments();
        else Debug.LogWarning("GameMode2Menu: no SceneFlow found. Press Play from the Rooms scene.", this);
    }
}