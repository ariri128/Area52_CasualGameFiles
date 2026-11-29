using UnityEngine;
using TMPro;
using UnityEngine.UI;

/*
 * Switches between game mode 2's panels: Start Game, Alien Selection, the game itself, Pause, and Game End
 * Goes on the GameMode2 object in the GameMode2 scene
 * Every time the player comes into the scene (from the UFO button), it opens on the Start Game panel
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

    [Header("Alien Selection panel")]
    [Tooltip("The GameMode2AlienSelection script on the Selection Panel.")]
    [SerializeField] private GameMode2AlienSelection alienSelection;

    [Header("Game")]
    [Tooltip("The GameMode2Game script (on the GameMode2 object).")]
    [SerializeField] private GameMode2Game game;

    [Header("Text")]
    [Tooltip("The game mode's name, shown at the top of the Start Game panel.")]
    [SerializeField] private string title = "Furniture Dodge";
    [Tooltip("{0} is replaced by the high score in whole seconds.")]
    [SerializeField] private string highScoreFormat = "High Score: {0} secs";

    public Panel Current { get; private set; }

    // The alien the player is playing as (picked on the Alien Selection panel)
    public OwnedAlien CurrentAlien { get; private set; }

    private void Awake()
    {
        startButton.onClick.AddListener(OnStartPressed);
        exitButton.onClick.AddListener(OnExitPressed);
    }

    // SceneFlow switches the scene's objects on every time the player comes in
    private void OnEnable()
    {
        if (game != null && game.CurrentState != GameMode2Game.State.Idle) game.StopRun();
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


    // START GAME PANEL

    private void OnStartPressed() => OpenSelection(GameMode2AlienSelection.Mode.FromStart);

    private void OnExitPressed()
    {
        if (SceneFlow.main != null) SceneFlow.main.ReturnToApartments();
        else Debug.LogWarning("GameMode2Menu: no SceneFlow found. Press Play from the Rooms scene.", this);
    }


    // ALIEN SELECTION PANEL

    public void OpenSelection(GameMode2AlienSelection.Mode mode)
    {
        if (alienSelection == null || selectionPanel == null)
        {
            Debug.LogWarning("GameMode2Menu: fill in Selection Panel and Alien Selection.", this);
            return;
        }
        alienSelection.Open(mode);
        Show(Panel.Selection);
    }

    // The selection panel's Play / Resume / Play Again button
    public void OnAlienChosen(OwnedAlien alien, GameMode2AlienSelection.Mode mode)
    {
        CurrentAlien = alien;

        if (game == null)
        {
            Debug.LogWarning("GameMode2Menu: fill in Game.", this);
            return;
        }

        if (mode == GameMode2AlienSelection.Mode.FromPause)
        {
            // Same run, new alien
            game.ChangeAlien(alien);
            game.Resume();
            Show(Panel.Game);
        }
        else
        {
            game.StartRun(alien); // Shows the Game panel itself
        }
    }

    // The selection panel's Return button: back to whichever panel opened it
    public void OnSelectionReturn(GameMode2AlienSelection.Mode mode)
    {
        switch (mode)
        {
            case GameMode2AlienSelection.Mode.FromPause: Show(Panel.Pause); break;
            case GameMode2AlienSelection.Mode.FromEnd: Show(Panel.End); break;
            default: Show(Panel.Start); break;
        }
    }
}