using UnityEngine;
using UnityEngine.Events;

/*
 * Keeps game mode 2's high score (the most seconds the player has lasted) and saves it
 * Goes on the GameMode2 object in the GameMode2 scene
 * The GameMode2 scene loads after the save has loaded, so this reads its part of the save when it wakes up
*/

[DefaultExecutionOrder(-100)] // Wakes up before the menu, so the menu shows the loaded high score
public class GameMode2Stats : MonoBehaviour
{
    public static GameMode2Stats main { get; private set; }

    // Fires when a new high score is set
    public UnityEvent onChanged = new UnityEvent();

    public float HighScore { get; private set; }

    private void Awake()
    {
        if (main != null && main != this)
        {
            Debug.LogWarning("More than one GameMode2Stats. Destroying the extra one.", this);
            Destroy(this);
            return;
        }
        main = this;

        if (SaveSystem.TryGetLoaded(out SaveData data) && data.gameMode2 != null)
            HighScore = data.gameMode2.highScore;
    }

    private void OnDestroy()
    {
        if (main == this) main = null;
    }

    // Call at the end of a run (or when leaving mid-run)
	// Returns true if it was a new high score
    public bool SubmitScore(float seconds)
    {
        if (seconds <= HighScore) return false;

        HighScore = seconds;
        onChanged.Invoke();
        if (SaveSystem.main != null) SaveSystem.main.Save(); // Saved straight away, not at the next auto-save
        return true;
    }

    public void WriteTo(SaveData data)
    {
        if (data.gameMode2 == null) data.gameMode2 = new GameMode2Save();
        data.gameMode2.highScore = HighScore;
    }

    [ContextMenu("Testing: Reset High Score")]
    private void ResetHighScore()
    {
        HighScore = 0f;
        onChanged.Invoke();
        Debug.Log("Game mode 2 high score reset to 0.", this);
    }
}