using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/*
 * The alien the player flies in game mode 2
 * Tap anywhere (not on a button) = it jumps up. Not tapping = it falls. It never moves left or right
 * Every tap does the sprite switch (eyes-closed sprite for a moment, then back)
 * Can't fly off the top of the screen (touching the top doesn't hurt)
 * Goes on a "Player" object (child of GameMode2) with a SpriteRenderer
*/

[RequireComponent(typeof(SpriteRenderer))]
public class GameMode2Player : MonoBehaviour
{
    [SerializeField] private GameMode2Game game;

    [Header("Position and size")]
    [Tooltip("Where across the screen the alien sits: 0 = left edge, 0.5 = middle, 1 = right edge.")]
    [Range(0.05f, 0.95f)] [SerializeField] private float xPosition = 0.3f;
    [Tooltip("How tall the alien is in world units, whatever the species' picture size. The screen is about 11.5 units tall.")]
    [SerializeField] private float alienHeight = 1.4f;
    [Tooltip("The alien pictures face left. Ticked = flipped to face right, towards the furniture.")]
    [SerializeField] private bool faceRight = true;
    [Tooltip("Gap kept between the alien and the top / bottom of the screen.")]
    [SerializeField] private float edgePadding = 0.15f;
    [Tooltip("Ticked = reaching the bottom edge (plus Edge Padding) kills the alien, like Flappy Bird. Unticked = it just stops there.")]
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

    [Header("Tap animation")]
    [Tooltip("How long the eyes-closed sprite shows after each tap.")]
    [SerializeField] private float switchSeconds = 0.15f;

    [Header("Sound")]
    [Tooltip("Plays on every tap. Can be left empty for now.")]
    [SerializeField] private AudioClip tapSound;
    [Range(0f, 1f)] [SerializeField] private float tapVolume = 0.6f;

    // Fires on every tap
    public UnityEvent onTap = new UnityEvent();

    // Fires once when the alien falls to the bottom (only if Die At Bottom is ticked)
    public UnityEvent onFellOut = new UnityEvent();

    public bool HasFallenOut { get; private set; }

    // True at the start of a run until the first tap - it hovers instead of falling
    public bool WaitingForFirstTap { get; private set; }

    public SpriteRenderer SpriteRenderer => spriteRenderer;

    private SpriteRenderer spriteRenderer;
    private Sprite openSprite, closedSprite;
    private float velocityY;
    private float switchTimer;
    private float hoverTime;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    // A fresh run: middle height, not moving
    public void Begin(OwnedAlien alien)
    {
        SetAlien(alien);
        velocityY = 0f;
        switchTimer = 0f;
        HasFallenOut = false;
        WaitingForFirstTap = true;
        hoverTime = 0f;
        transform.localRotation = Quaternion.identity;
        transform.localPosition = new Vector3(XFromArea(), game.Area.center.y, 0f);
    }

    // Swaps the picture only - position and speed stay as they are
    public void SetAlien(OwnedAlien alien)
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();

        openSprite = alien != null && alien.species != null ? alien.species.sprite : null;
        closedSprite = alien != null && alien.species != null ? alien.species.spriteEyesClosed : null;
        spriteRenderer.sprite = openSprite;
        spriteRenderer.flipX = faceRight;

        // Same height on screen whatever the species' picture size
        if (openSprite != null && openSprite.bounds.size.y > 0f)
        {
            float scale = alienHeight / openSprite.bounds.size.y;
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }

    private void Update()
    {
        if (game == null || !game.IsPlaying) return;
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

        // Tips its nose up while rising, down while falling (mirrored if it isn't facing right)
        float tilt = Mathf.Clamp(velocityY * tiltPerSpeed, -maxTilt, maxTilt);
        transform.localRotation = Quaternion.Euler(0f, 0f, faceRight ? tilt : -tilt);

        // Sprite switch back to eyes open
        if (switchTimer > 0f)
        {
            switchTimer -= dt;
            if (switchTimer <= 0f) spriteRenderer.sprite = openSprite;
        }

        if (fellOut)
        {
            HasFallenOut = true;
            onFellOut.Invoke();
        }
    }

    private void Flap()
    {
        velocityY = tapUpSpeed;

        if (closedSprite != null)
        {
            spriteRenderer.sprite = closedSprite;
            switchTimer = switchSeconds;
        }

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
        if (spriteRenderer.sprite == null) return 0f;
        return spriteRenderer.sprite.bounds.extents.y * Mathf.Abs(transform.localScale.y);
    }
}