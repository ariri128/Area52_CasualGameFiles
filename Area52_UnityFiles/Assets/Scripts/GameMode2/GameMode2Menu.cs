using UnityEngine;
using TMPro;
using UnityEngine.UI;

/*
 * Switches between game mode 2's panels: Start Game, Alien Selection, the game itself, Pause, and Game End
 * Goes on the GameMode2 object in the GameMode2 scene
 * Every time the player comes into the scene (from the UFO button), it opens on the Start Game panel
 *
 * Paying out a run ("settling"): the score becomes the High Score if it beat it, and the coins go into the wallet
 *   Pause -> Main Menu / Exit settles the run, then throws it away
 *   Dying settles the run as the Game End panel opens, so Play Again / Change Aliens / Main Menu / Exit all keep the coins
 *   A run is only ever settled once
*/

public class GameMode2Menu : MonoBehaviour
{
    public enum Panel { Start, Selection, Game, Pause, End }

    [Header("Panels")]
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
    [Tooltip("The GameMode2Coins script (on the GameMode2 object) - this run's coins.")]
    [SerializeField] private GameMode2Coins coins;
    [Tooltip("The pause icon in the top-right of the Game panel.")]
    [SerializeField] private Button pauseButton;

    [Header("Pause panel")]
    [SerializeField] private TMP_Text pauseScoreText;
    [SerializeField] private TMP_Text pauseCoinsText;
    [SerializeField] private Button pauseChangeAlienButton;
    [SerializeField] private Button pauseResumeButton;
    [SerializeField] private Button pauseMainMenuButton;
    [SerializeField] private Button pauseExitButton;

    [Header("Game End panel")]
    [SerializeField] private TMP_Text endScoreText;
    [SerializeField] private TMP_Text endCoinsText;
    [SerializeField] private Button endChangeAliensButton;
    [SerializeField] private Button endPlayAgainButton;
    [SerializeField] private Button endMainMenuButton;
    [SerializeField] private Button endExitButton;

    [Header("Text")]
    [Tooltip("The game mode's name, shown at the top of the Start Game panel.")]
    [SerializeField] private string title = "Furniture Dodge";
    [Tooltip("{0} is replaced by the high score in whole seconds.")]
    [SerializeField] private string highScoreFormat = "High Score: {0} secs";
    [Tooltip("{0} = whole seconds survived so far.")]
    [SerializeField] private string pauseScoreFormat = "Current Score: {0} secs";
    [Tooltip("{0} = whole seconds survived.")]
    [SerializeField] private string endScoreFormat = "Score: {0} secs";
    [Tooltip("Added after the Game End score when it's a new high score. Empty = nothing added.")]
    [SerializeField] private string newHighScoreText = "  <color=#E8A317>New High Score!</color>";
    [Tooltip("{0} = coins collected this run.")]
    [SerializeField] private string coinsFormat = "Coins Collected: {0}";

    public Panel Current { get; private set; }

    // The alien the player is playing as (picked on the Alien Selection panel)
    public OwnedAlien CurrentAlien { get; private set; }

    private bool settled;        // This run's score and coins have been paid out
    private bool lastWasHighScore;

    private void Awake()
    {
        startButton.onClick.AddListener(() => OpenSelection(GameMode2AlienSelection.Mode.FromStart));
        exitButton.onClick.AddListener(LeaveScene);

        if (pauseButton != null) pauseButton.onClick.AddListener(PauseGame);

        if (pauseChangeAlienButton != null) pauseChangeAlienButton.onClick.AddListener(() => OpenSelection(GameMode2AlienSelection.Mode.FromPause));
        if (pauseResumeButton != null) pauseResumeButton.onClick.AddListener(ResumeGame);
        if (pauseMainMenuButton != null) pauseMainMenuButton.onClick.AddListener(SettleAndGoToMainMenu);
        if (pauseExitButton != null) pauseExitButton.onClick.AddListener(SettleAndLeave);

        if (endChangeAliensButton != null) endChangeAliensButton.onClick.AddListener(() => OpenSelection(GameMode2AlienSelection.Mode.FromEnd));
        if (endPlayAgainButton != null) endPlayAgainButton.onClick.AddListener(PlayAgain);
        if (endMainMenuButton != null) endMainMenuButton.onClick.AddListener(SettleAndGoToMainMenu);
        if (endExitButton != null) endExitButton.onClick.AddListener(SettleAndLeave);

        if (game != null) game.onRunStarted.AddListener(() => settled = false);
    }

    // SceneFlow switches the scene's objects on every time the player comes in
    private void OnEnable()
    {
        if (game != null && game.CurrentState != GameMode2Game.State.Idle)
        {
            Settle(); // Shouldn't happen, but never loses the player's coins
            game.StopRun();
        }
        Show(Panel.Start);
    }

    // Phones: the app going into the background mid-run pauses the game
    private void OnApplicationPause(bool paused)
    {
        if (paused && game != null && game.IsPlaying) PauseGame();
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

        switch (panel)
        {
            case Panel.Start: RefreshStartPanel(); break;
            case Panel.Pause: RefreshPausePanel(); break;
            case Panel.End: Settle(); RefreshEndPanel(); break; // Dying pays out straight away
        }
    }

    private static void SetShown(GameObject target, bool shown)
    {
        if (target != null && target.activeSelf != shown) target.SetActive(shown);
    }


    // PAYING OUT

    private int RunSeconds => game != null ? Mathf.FloorToInt(game.Elapsed) : 0;
    private int RunCoins => coins != null ? coins.CoinsCollected : 0;

    // High score + coins into the wallet - only once per run
    private void Settle()
    {
        if (settled || game == null) return;
        settled = true;

        lastWasHighScore = GameMode2Stats.main != null && GameMode2Stats.main.SubmitScore(game.Elapsed);

        if (RunCoins > 0)
        {
            if (CoinBank.main != null) CoinBank.main.Earn(RunCoins);
            else Debug.LogWarning("GameMode2Menu: no CoinBank - the coins couldn't be paid. Press Play from the Rooms scene.", this);
        }

        if (SaveSystem.main != null) SaveSystem.main.Save(); // Coins and high score saved straight away
    }


    // START GAME PANEL

    private void RefreshStartPanel()
    {
        if (titleText != null) titleText.text = title;

        float best = GameMode2Stats.main != null ? GameMode2Stats.main.HighScore : 0f;
        if (highScoreText != null) highScoreText.text = string.Format(highScoreFormat, Mathf.FloorToInt(best));
    }

    private void LeaveScene()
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


    // PAUSE PANEL

    private void PauseGame()
    {
        if (game == null || !game.IsPlaying) return; // Not while dying or already paused
        game.Pause();
        Show(Panel.Pause);
    }

    private void ResumeGame()
    {
        game.Resume();
        Show(Panel.Game);
    }

    private void RefreshPausePanel()
    {
        if (pauseScoreText != null) pauseScoreText.text = string.Format(pauseScoreFormat, RunSeconds);
        if (pauseCoinsText != null) pauseCoinsText.text = string.Format(coinsFormat, RunCoins);
    }


    // GAME END PANEL

    private void RefreshEndPanel()
    {
        string score = string.Format(endScoreFormat, RunSeconds);
        if (lastWasHighScore) score += newHighScoreText;

        if (endScoreText != null) endScoreText.text = score;
        if (endCoinsText != null) endCoinsText.text = string.Format(coinsFormat, RunCoins);
    }

    private void PlayAgain()
    {
        if (CurrentAlien == null) { OpenSelection(GameMode2AlienSelection.Mode.FromEnd); return; }
        game.StartRun(CurrentAlien); // Same alien, new random course
    }


    // LEAVING A RUN (Pause or Game End)

    private void SettleAndGoToMainMenu()
    {
        Settle();
        game.StopRun();
        Show(Panel.Start); // Shows the new high score
    }

    private void SettleAndLeave()
    {
        Settle();
        game.StopRun();
        LeaveScene();
    }
}