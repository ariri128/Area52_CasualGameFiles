using UnityEngine;
using TMPro;

/*
 * Extra sound and visual feedback for game mode 2
 *   - Its own background music while the player is in the GameMode2 scene. Leaving puts back the track the player
 *     picked on the radio (for the Rooms and Breeding Room)
 *   - A pulsing "Tap to fly!" hint while the alien hovers at the start of a run
 *   - A sound when a run starts
 *   - Every Milestone Seconds survived: the score pops bigger and a sound plays
 *   - A sound when a new high score is set
 * Goes on the GameMode2 object. Every sound can be left empty
*/

public class GameMode2Feedback : MonoBehaviour
{
    [Header("Parts")]
    [SerializeField] private GameMode2Game game;
    [SerializeField] private GameMode2Player player;

    [Header("Music")]
    [Tooltip("Plays on a loop while the player is in game mode 2 (all its panels). Empty = the radio track keeps playing.")]
    [SerializeField] private AudioClip gameMode2Music;

    [Header("Tap to fly hint")]
    [Tooltip("Text shown while the alien is waiting for the first tap.")]
    [SerializeField] private TMP_Text tapHint;
    [Tooltip("Pulses per second.")]
    [SerializeField] private float hintPulseSpeed = 1.5f;

    [Header("Score milestones")]
    [Tooltip("The score text, which pops bigger at every milestone.")]
    [SerializeField] private RectTransform scoreText;
    [Tooltip("Every this many seconds survived. 0 = off.")]
    [SerializeField] private int milestoneSeconds = 10;
    [SerializeField] private float popScale = 1.35f;
    [SerializeField] private float popSeconds = 0.3f;

    [Header("Sounds (all optional)")]
    [SerializeField] private AudioClip runStartSound;
    [Range(0f, 1f)] [SerializeField] private float runStartVolume = 0.8f;
    [SerializeField] private AudioClip milestoneSound;
    [Range(0f, 1f)] [SerializeField] private float milestoneVolume = 0.7f;
    [SerializeField] private AudioClip newHighScoreSound;
    [Range(0f, 1f)] [SerializeField] private float newHighScoreVolume = 1f;

    private AudioClip musicBefore;
    private int lastMilestone;
    private float popTimer = -1f;
    private float hintPhase;

    private void Awake()
    {
        game.onRunStarted.AddListener(OnRunStarted);
        if (tapHint != null) tapHint.gameObject.SetActive(false);
    }

    private void Start()
    {
        if (GameMode2Stats.main != null) GameMode2Stats.main.onChanged.AddListener(OnNewHighScore);
    }

    private void OnDestroy()
    {
        if (GameMode2Stats.main != null) GameMode2Stats.main.onChanged.RemoveListener(OnNewHighScore);
    }


    // MUSIC - SceneFlow switches this object on when the player comes in, and off when they leave

    private void OnEnable()
    {
        if (gameMode2Music == null || AudioManager.main == null) return;

        AudioClip current = AudioManager.main.CurrentMusic;
        if (current != gameMode2Music) musicBefore = current;
        AudioManager.main.SetMusic(gameMode2Music);
    }

    private void OnDisable()
    {
        if (gameMode2Music == null || AudioManager.main == null) return;

        // The track picked on the radio, or whatever was playing before
        AudioClip back = MusicShop.main != null && MusicShop.main.CurrentTrack != null
            ? MusicShop.main.CurrentTrack.clip
            : musicBefore;
        if (back != null) AudioManager.main.SetMusic(back);

        if (tapHint != null) tapHint.gameObject.SetActive(false);
    }


    // EVERY FRAME

    private void Update()
    {
        UpdateHint();
        UpdateMilestones();
        UpdatePop();
    }

    private void UpdateHint()
    {
        if (tapHint == null) return;

        bool show = game.IsPlaying && player.WaitingForFirstTap;
        if (tapHint.gameObject.activeSelf != show) tapHint.gameObject.SetActive(show);
        if (!show) return;

        hintPhase += Time.deltaTime * hintPulseSpeed * Mathf.PI * 2f;
        Color c = tapHint.color;
        c.a = 0.55f + 0.45f * (Mathf.Sin(hintPhase) + 1f) * 0.5f; // 0.55 -> 1
        tapHint.color = c;
    }

    private void UpdateMilestones()
    {
        if (!game.IsPlaying || milestoneSeconds <= 0) return;

        int milestone = Mathf.FloorToInt(game.Elapsed / milestoneSeconds);
        if (milestone <= lastMilestone) return;
        lastMilestone = milestone;

        popTimer = 0f;
        if (milestoneSound != null) AudioManager.PlaySound(milestoneSound, milestoneVolume);
    }

    private void UpdatePop()
    {
        if (popTimer < 0f || scoreText == null) return;

        popTimer += Time.deltaTime;
        float p = Mathf.Clamp01(popTimer / Mathf.Max(0.01f, popSeconds));
        float s = 1f + (popScale - 1f) * Mathf.Sin(p * Mathf.PI); // 1 -> bigger -> 1
        scoreText.localScale = new Vector3(s, s, 1f);
        if (p >= 1f) popTimer = -1f;
    }


    // EVENTS

    private void OnRunStarted()
    {
        lastMilestone = 0;
        popTimer = -1f;
        if (scoreText != null) scoreText.localScale = Vector3.one;
        if (runStartSound != null) AudioManager.PlaySound(runStartSound, runStartVolume);
    }

    private void OnNewHighScore()
    {
        if (newHighScoreSound != null) AudioManager.PlaySound(newHighScoreSound, newHighScoreVolume);
    }
}