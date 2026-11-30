using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/*
 * The spaceship the player flies in game mode 2, with the chosen alien in its glass (like the exploration ship)
 * Tap anywhere (not on a button) = the ship jumps up. Not tapping = it falls. It never moves left or right
 * The ship tips its nose up while rising and down while falling - the alien in the glass tips with it
 * The alien blinks (sprite switch) at random, like in the apartment - not on every tap
 * Can't fly off the top of the screen (touching the top doesn't hurt). Falling to the bottom kills it, like Flappy Bird
 * At the start of a run it hovers in place until the first tap
 * Goes on a "Player" object (child of GameMode2) with the ship's SpriteRenderer; the alien is a child SpriteRenderer
*/

[RequireComponent(typeof(SpriteRenderer))]
public class GameMode2Player : MonoBehaviour
{
    [SerializeField] private GameMode2Game game;

    [Header("Ship")]
    [Tooltip("How tall the ship is in world units. The screen is about 11.5 units tall.")]
    [SerializeField] private float shipHeight = 1.6f;
    [Tooltip("Ticked = the ship's picture is mirrored. Only needed if the ship art faces the wrong way.")]
    [SerializeField] private bool flipShip = false;

    [Header("Alien in the glass")]
    [Tooltip("The alien's picture in the glass: a child Sprite Renderer placed where the glass is (same as the exploration ship).")]
    [SerializeField] private SpriteRenderer passenger;
    [Tooltip("Biggest the alien can be in the glass (width, height), in the ship's own units. " +
             "Shown as a yellow box when Player is selected. Bigger aliens are shrunk to fit.")]
    [SerializeField] private Vector2 passengerMaxSize = new Vector2(3f, 3f);
    [Tooltip("The alien pictures face left. Ticked = the alien is flipped to face right, towards the furniture.")]
    [SerializeField] private bool faceRight = true;
    [Tooltip("Shortest and longest time (seconds) the alien's eyes stay open between blinks. Same as in the apartment.")]
    [SerializeField] private Vector2 secondsBetweenBlinks = new Vector2(5f, 6f);
    [Tooltip("How long (seconds) the eyes-closed sprite shows for each blink.")]
    [SerializeField] private float blinkSeconds = 0.15f;

    [Header("Position")]
    [Tooltip("Where across the screen the ship sits: 0 = left edge, 0.5 = middle, 1 = right edge.")]
    [Range(0.05f, 0.95f)] [SerializeField] private float xPosition = 0.3f;
    [Tooltip("Gap kept between the ship and the top / bottom of the screen.")]
    [SerializeField] private float edgePadding = 0.15f;
    [Tooltip("Ticked = reaching the bottom edge (plus Edge Padding) kills the ship, like Flappy Bird. Unticked = it just stops there.")]
    [SerializeField] private bool dieAtBottom = true;

    [Header("Movement")]
    [Tooltip("Upward speed each tap gives (units per second).")]
    [SerializeField] private float tapUpSpeed = 7f;
    [Tooltip("How fast it speeds up falling (units per second, per second).")]
    [SerializeField] private float gravity = 18f;
    [Tooltip("Fastest it can fall.")]
    [SerializeField] private float maxFallSpeed = 10f;

    [Header("Tilt")]
    [Tooltip("Most it tips up or down (degrees).")]
    [SerializeField] private float maxTilt = 18f;
    [Tooltip("Degrees of tip per unit of up/down speed.")]
    [SerializeField] private float tiltPerSpeed = 2.5f;

    [Header("Tap sound")]
    [Tooltip("Plays on every tap - a little tap or a spaceship sound. Can be left empty.")]
    [SerializeField] private AudioClip tapSound;
    [Range(0f, 1f)] [SerializeField] private float tapVolume = 0.6f;

    // Fires on every tap
    public UnityEvent onTap = new UnityEvent();

    // Fires once when the ship falls to the bottom (only if Die At Bottom is ticked)
    public UnityEvent onFellOut = new UnityEvent();

    public bool HasFallenOut { get; private set; }

    // True at the start of a run until the first tap - it hovers instead of falling
    public bool WaitingForFirstTap { get; private set; }

    // The ship's picture (the hit glow, coins and hits all go by this)
    public SpriteRenderer SpriteRenderer => shipRenderer;
    public SpriteRenderer Passenger => passenger;

    private SpriteRenderer shipRenderer;
    private Sprite openSprite, closedSprite;
    private Vector3 passengerSpot;
    private bool passengerSpotSaved;
    private float velocityY;
    private float hoverTime;
    private float blinkTimer;
    private bool showingClosed;

    private void Awake()
    {
        shipRenderer = GetComponent<SpriteRenderer>();
        SavePassengerSpot();
    }

    private void SavePassengerSpot()
    {
        if (passengerSpotSaved || passenger == null) return;
        passengerSpot = passenger.transform.localPosition;
        passengerSpotSaved = true;
    }

    // A fresh run: middle height, not moving
    public void Begin(OwnedAlien alien)
    {
        SetAlien(alien);
        velocityY = 0f;
        HasFallenOut = false;
        WaitingForFirstTap = true;
        hoverTime = 0f;
        SetVisible(true);
        transform.localRotation = Quaternion.identity;
        transform.localPosition = new Vector3(XFromArea(), game.Area.center.y, 0f);
    }

    // Swaps the alien in the glass only - the ship's position and speed stay as they are
    public void SetAlien(OwnedAlien alien)
    {
        if (shipRenderer == null) shipRenderer = GetComponent<SpriteRenderer>();
        SavePassengerSpot();

        // The ship: same height on screen whatever its picture size
        shipRenderer.flipX = flipShip;
        Sprite ship = shipRenderer.sprite;
        if (ship != null && ship.bounds.size.y > 0f)
        {
            float scale = shipHeight / ship.bounds.size.y;
            transform.localScale = new Vector3(scale, scale, 1f);
        }

        // The alien in the glass
        openSprite = alien != null && alien.species != null ? alien.species.sprite : null;
        closedSprite = alien != null && alien.species != null ? alien.species.spriteEyesClosed : null;
        showingClosed = false;
        blinkTimer = Random.Range(secondsBetweenBlinks.x, secondsBetweenBlinks.y);
        ShowPassenger(openSprite);
    }

    // Shows the alien in the glass, shrunk to fit the glass and centered in it (same as the exploration ship)
    private void ShowPassenger(Sprite sprite)
    {
        if (passenger == null) return;

        passenger.sprite = sprite;
        passenger.flipX = faceRight;
        if (sprite == null) return;

        Vector2 size = sprite.bounds.size;
        float fit = Mathf.Min(passengerMaxSize.x / size.x, passengerMaxSize.y / size.y);
        passenger.transform.localScale = Vector3.one * fit;

        Vector3 center = sprite.bounds.center;
        if (faceRight) center.x = -center.x; // Flipped, so its middle is mirrored too
        passenger.transform.localPosition = passengerSpot - center * fit;
    }

    // Shows or hides the ship and the alien together (the flicker after a hit)
    public void SetVisible(bool visible)
    {
        if (shipRenderer != null) shipRenderer.enabled = visible;
        if (passenger != null) passenger.enabled = visible && passenger.sprite != null;
    }

    private void Update()
    {
        if (game == null) return;

        // The alien blinks whenever the game is running (not while paused or after dying)
        if (game.IsPlaying) UpdateBlink(Time.deltaTime);

        if (!game.IsPlaying) return;
        float dt = Time.deltaTime;

        if (TappedThisFrame())
        {
            WaitingForFirstTap = false;
            Flap();
        }

        // Before the first tap: gently bobs in the middle of the screen instead of falling
        if (WaitingForFirstTap)
        {
            hoverTime += dt;
            transform.localPosition = new Vector3(XFromArea(), game.Area.center.y + Mathf.Sin(hoverTime * 4f) * 0.15f, 0f);
            transform.localRotation = Quaternion.identity;
            return;
        }

        // Falling
        velocityY = Mathf.Max(velocityY - gravity * dt, -maxFallSpeed);

        // Moving, kept inside the screen
        Rect area = game.Area;
        float halfHeight = HalfHeight();
        float top = area.yMax - halfHeight - edgePadding;
        float bottom = area.yMin + halfHeight + edgePadding;

        Vector3 pos = transform.localPosition;
        pos.x = XFromArea(); // Follows the Inspector setting live
        pos.y += velocityY * dt;
        if (pos.y > top) { pos.y = top; velocityY = Mathf.Min(velocityY, 0f); }
        bool fellOut = false;
        if (pos.y < bottom)
        {
            pos.y = bottom;
            velocityY = Mathf.Max(velocityY, 0f);
            fellOut = dieAtBottom && !HasFallenOut;
        }
        pos.z = 0f;
        transform.localPosition = pos;

        // The ship tips its nose up while rising, down while falling (the alien in the glass tips with it)
        float tilt = Mathf.Clamp(velocityY * tiltPerSpeed, -maxTilt, maxTilt);
        transform.localRotation = Quaternion.Euler(0f, 0f, tilt);

        if (fellOut)
        {
            HasFallenOut = true;
            onFellOut.Invoke();
        }
    }

    // Eyes open for 5-6 seconds, a quick blink, then open again (like FloatingAlien in the apartment)
    private void UpdateBlink(float dt)
    {
        if (passenger == null || closedSprite == null) return;

        blinkTimer -= dt;
        if (blinkTimer > 0f) return;

        showingClosed = !showingClosed;
        passenger.sprite = showingClosed ? closedSprite : openSprite;
        blinkTimer = showingClosed ? blinkSeconds : Random.Range(secondsBetweenBlinks.x, secondsBetweenBlinks.y);
    }

    private void Flap()
    {
        velocityY = tapUpSpeed;
        if (tapSound != null) AudioManager.PlaySound(tapSound, tapVolume);
        onTap.Invoke();
    }

    // A new press this frame that didn't start on a button (the pause button handles its own taps)
    // Space bar also works, for testing in the Editor
    private static bool TappedThisFrame()
    {
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) return true;

        Pointer pointer = Pointer.current;
        if (pointer == null || !pointer.press.wasPressedThisFrame) return false;
        return !UIPointer.IsOverScreenUI(pointer.position.ReadValue());
    }

    private float XFromArea() => game.Area.xMin + game.Area.width * xPosition;

    private float HalfHeight()
    {
        if (shipRenderer.sprite == null) return 0f;
        return shipRenderer.sprite.bounds.extents.y * Mathf.Abs(transform.localScale.y);
    }


    // HIT SHAPE - a capsule (a line with a radius) that fits the wide ship and turns with it

    // hitSize < 1 makes it a bit smaller than the ship's picture, to be fair
    public void GetHitLine(float hitSize, out Vector3 start, out Vector3 end, out float radius)
    {
        Sprite ship = shipRenderer != null ? shipRenderer.sprite : null;
        if (ship == null)
        {
            start = end = transform.position;
            radius = 0.5f;
            return;
        }

        Bounds b = ship.bounds; // In the ship's own (unscaled) space
        Vector3 center = transform.TransformPoint(b.center);
        Vector3 halfWidth = transform.TransformVector(new Vector3(b.extents.x, 0f, 0f)); // Turns and scales with the ship
        float halfHeightWorld = transform.TransformVector(new Vector3(0f, b.extents.y, 0f)).magnitude;

        radius = halfHeightWorld * hitSize;
        float lineHalf = Mathf.Max(0f, halfWidth.magnitude * hitSize - radius);
        Vector3 along = halfWidth.sqrMagnitude > 0f ? halfWidth.normalized * lineHalf : Vector3.zero;
        start = center - along;
        end = center + along;
    }

    // Shortest distance from a point to the middle line of the hit shape (minus nothing - add the radius yourself)
    public static float DistanceToLine(Vector3 point, Vector3 start, Vector3 end)
    {
        Vector3 line = end - start;
        float t = line.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(point - start, line) / line.sqrMagnitude) : 0f;
        return Vector3.Distance(point, start + line * t);
    }

    // The yellow box shows how big the alien can be in the glass
    private void OnDrawGizmosSelected()
    {
        if (passenger == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.matrix = transform.localToWorldMatrix;
        Vector3 center = Application.isPlaying && passengerSpotSaved ? passengerSpot : passenger.transform.localPosition;
        Gizmos.DrawWireCube(center, new Vector3(passengerMaxSize.x, passengerMaxSize.y, 0f));
    }
}