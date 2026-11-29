using UnityEngine;
using TMPro;
using UnityEngine.Events;

/*
 * Runs one game of game mode 2: starts it, counts the seconds survived (the score), pauses and resumes it
 * Goes on the GameMode2 object in the GameMode2 scene
 * Pausing does NOT touch Time.timeScale - the Rooms scene keeps running underneath (hunger, breeding, exploring, coins)
 * Instead, everything in the minigame checks IsPlaying / uses DeltaTime, which is 0 while paused
 * Also works out the play area: the part of the world the camera can see at the GameMode2 object's depth
*/

public class GameMode2Game : MonoBehaviour
{
    public enum State { Idle, Playing, Paused, Ended }

    public static GameMode2Game main { get; private set; }

    [Header("Parts")]
    [SerializeField] private GameMode2Menu menu;
    [Tooltip("The GameMode2 scene's Main Camera.")]
    [SerializeField] private Camera cam;
    [SerializeField] private GameMode2Player player;

    [Header("Score")]
    [Tooltip("Optional. Shows the seconds survived while playing.")]
    [SerializeField] private TMP_Text scoreText;
    [Tooltip("{0} is replaced by the whole seconds survived.")]
    [SerializeField] private string scoreFormat = "{0}";

    // Fires when a new run starts (spawners clear old furniture and coins), and when a run is thrown away
    public UnityEvent onRunStarted = new UnityEvent();
    public UnityEvent onRunStopped = new UnityEvent();

    public State CurrentState { get; private set; } = State.Idle;
    public bool IsPlaying => CurrentState == State.Playing;

    // Seconds survived this run = the score
    public float Elapsed { get; private set; }

    public OwnedAlien Alien { get; private set; }

    // 0 while paused or not playing, so anything moved with it freezes when the game is paused
    public float DeltaTime => IsPlaying ? Time.deltaTime : 0f;

    // What the camera can see, in the GameMode2 object's own space (x/y), at its depth
    public Rect Area { get; private set; }

    private int lastSecondShown = -1;

    private void Awake()
    {
        if (main != null && main != this)
        {
            Debug.LogWarning("More than one GameMode2Game. Destroying the extra one.", this);
            Destroy(this);
            return;
        }
        main = this;

        if (cam == null) cam = GetComponentInChildren<Camera>();
        RefreshArea();
        if (player != null) player.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (main == this) main = null;
    }

    private void Update()
    {
        RefreshArea(); // Cheap, and keeps up if the screen rotates or resizes

        if (!IsPlaying) return;
        Elapsed += Time.deltaTime;
        RefreshScore();
    }


    // RUNS

    public void StartRun(OwnedAlien alien)
    {
        Alien = alien;
        Elapsed = 0f;
        lastSecondShown = -1;
        RefreshScore();

        RefreshArea();
        player.gameObject.SetActive(true);
        player.Begin(alien);

        CurrentState = State.Playing;
        menu.Show(GameMode2Menu.Panel.Game);
        onRunStarted.Invoke();
    }

    public void Pause()
    {
        if (CurrentState == State.Playing) CurrentState = State.Paused;
    }

    public void Resume()
    {
        if (CurrentState == State.Paused) CurrentState = State.Playing;
    }

    // From the Pause panel's Change Alien: everything stays the same except the alien
    public void ChangeAlien(OwnedAlien alien)
    {
        Alien = alien;
        player.SetAlien(alien);
    }

    // The player has lost their last heart (step 8)
    public void EndRun()
    {
        if (CurrentState == State.Playing) CurrentState = State.Ended;
    }

    // Throws the run away (going back to the Start panel / leaving the scene): hides the alien, clears the course
    public void StopRun()
    {
        CurrentState = State.Idle;
        if (player != null) player.gameObject.SetActive(false);
        onRunStopped.Invoke();
    }

    private void RefreshScore()
    {
        int seconds = Mathf.FloorToInt(Elapsed);
        if (seconds == lastSecondShown) return;
        lastSecondShown = seconds;
        if (scoreText != null) scoreText.text = string.Format(scoreFormat, seconds);
    }


    // PLAY AREA

    private void RefreshArea()
    {
        if (cam == null) return;

        // Where the camera is, seen from this object
        Vector3 camLocal = transform.InverseTransformPoint(cam.transform.position);
        float distance = Mathf.Abs(camLocal.z);

        float halfHeight = cam.orthographic
            ? cam.orthographicSize
            : distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfWidth = halfHeight * cam.aspect;

        Area = new Rect(camLocal.x - halfWidth, camLocal.y - halfHeight, halfWidth * 2f, halfHeight * 2f);
    }

    // Draws the play area in the Scene view when GameMode2 is selected
    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) RefreshArea();
        Gizmos.color = Color.cyan;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Area.center, new Vector3(Area.width, Area.height, 0f));
    }
}