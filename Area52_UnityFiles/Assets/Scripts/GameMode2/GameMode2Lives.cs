using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/*
 * Game mode 2's 3 hearts (lives)
 * Each time the alien hits a piece of furniture:
 *   - a heart turns grey (and does a little pop)
 *   - the red glow the aliens use for hunger flashes behind the alien, and the camera gives a small shake
 *   - the alien blinks for a moment and can't be hit again until it stops (so one piece can't take every heart)
 *   - the hit sound plays
 * The third hit ends the run; after a short pause the Game End panel opens
*/

public class GameMode2Lives : MonoBehaviour
{
    [Header("Parts")]
    [SerializeField] private GameMode2Game game;
    [SerializeField] private GameMode2Menu menu;
    [SerializeField] private GameMode2Player player;
    [SerializeField] private GameMode2FurnitureSpawner furniture;
    [Tooltip("The GameMode2 scene's Main Camera, for the shake. Optional.")]
    [SerializeField] private Transform cameraToShake;

    [Header("Hearts")]
    [Tooltip("The heart Images, left to right. The right-most one goes grey first.")]
    [SerializeField] private Image[] hearts = new Image[3];
    [SerializeField] private Sprite fullHeart;
    [SerializeField] private Sprite emptyHeart;

    [Header("After a hit")]
    [Tooltip("Seconds the alien blinks and can't be hit again.")]
    [SerializeField] private float safeSeconds = 1.2f;
    [Tooltip("Blinks per second while safe.")]
    [SerializeField] private float blinksPerSecond = 10f;

    [Header("Red glow flash")]
    [Tooltip("Optional. A soft white blob. Empty = makes one in code (same as the hunger glow).")]
    [SerializeField] private Sprite glowSprite;
    [Tooltip("Same red as the hunger glow.")]
    [SerializeField] private Color glowColor = new Color(1f, 0.15f, 0.15f, 1f);
    [Tooltip("How big the glow is compared to the ship (it's an oval the ship's shape).")]
    [SerializeField] private float glowSize = 1.6f;
    [Range(0f, 1f)] [SerializeField] private float glowStrength = 0.85f;
    [Tooltip("Seconds the flash takes to fade out.")]
    [SerializeField] private float glowSeconds = 0.5f;

    [Header("Camera shake")]
    [SerializeField] private float shakeSeconds = 0.2f;
    [Tooltip("How far the camera moves (units). 0 = no shake.")]
    [SerializeField] private float shakeAmount = 0.15f;

    [Header("Dying")]
    [Tooltip("Seconds between the last hit and the Game End panel opening.")]
    [SerializeField] private float deathDelay = 0.6f;

    [Header("Sound")]
    [Tooltip("Plays on every hit. Can be left empty for now.")]
    [SerializeField] private AudioClip hitSound;
    [Range(0f, 1f)] [SerializeField] private float hitVolume = 1f;
    [Tooltip("Plays when the last heart is lost. Can be left empty for now.")]
    [SerializeField] private AudioClip deathSound;
    [Range(0f, 1f)] [SerializeField] private float deathVolume = 1f;

    // Fires with the hearts left after each hit, and when the player dies
    public UnityEvent<int> onHit = new UnityEvent<int>();
    public UnityEvent onDied = new UnityEvent();

    public int Lives { get; private set; }
    public int MaxLives => hearts.Length;

    private static Sprite generatedGlow;
    private SpriteRenderer glow;
    private float safeTimer;
    private float glowTimer;
    private float shakeTimer;
    private Vector3 cameraRestPosition;
    private float deathTimer = -1f;
    private int poppingHeart = -1;
    private float heartPopTimer;
    private const float HeartPopSeconds = 0.25f;

    private void Awake()
    {
        game.onRunStarted.AddListener(ResetLives);
        game.onRunStopped.AddListener(ResetEffects);
        furniture.onPlayerHit.AddListener(OnHit);
        player.onFellOut.AddListener(OnFellOut);

        if (cameraToShake != null) cameraRestPosition = cameraToShake.localPosition;
        MakeGlow();
        ResetLives();
    }

    private void ResetLives()
    {
        Lives = MaxLives;
        for (int i = 0; i < hearts.Length; i++)
        {
            if (hearts[i] == null) continue;
            hearts[i].sprite = fullHeart;
            hearts[i].rectTransform.localScale = Vector3.one;
        }
        ResetEffects();
    }

    // Everything back to normal: alien showing, no glow, camera still
    private void ResetEffects()
    {
        safeTimer = 0f;
        glowTimer = 0f;
        shakeTimer = 0f;
        deathTimer = -1f;
        poppingHeart = -1;
        if (player != null && player.SpriteRenderer != null) player.SetVisible(true);
        if (glow != null) glow.enabled = false;
        if (cameraToShake != null) cameraToShake.localPosition = cameraRestPosition;
    }


    // HITS

    private void OnHit(GameMode2Obstacle piece)
    {
        if (!game.IsPlaying || safeTimer > 0f || Lives <= 0) return; // Still blinking from the last hit

        Lives--;
        int heartIndex = Lives; // Right-most full heart
        if (heartIndex >= 0 && heartIndex < hearts.Length && hearts[heartIndex] != null)
        {
            hearts[heartIndex].sprite = emptyHeart;
            poppingHeart = heartIndex;
            heartPopTimer = 0f;
        }

        glowTimer = glowSeconds;
        shakeTimer = shakeSeconds;
        onHit.Invoke(Lives);

        if (Lives > 0)
        {
            safeTimer = safeSeconds;
            if (hitSound != null) AudioManager.PlaySound(hitSound, hitVolume);
        }
        else
        {
            Die();
        }
    }

    // Fell to the bottom: every heart left goes grey at once
    private void OnFellOut()
    {
        if (!game.IsPlaying || Lives <= 0) return;

        Lives = 0;
        for (int i = 0; i < hearts.Length; i++)
            if (hearts[i] != null) hearts[i].sprite = emptyHeart;
        poppingHeart = 0;       // The last heart pops
        heartPopTimer = 0f;

        safeTimer = 0f;
        player.SetVisible(true);
        glowTimer = glowSeconds;
        shakeTimer = shakeSeconds;
        onHit.Invoke(Lives);
        Die();
    }

    private void Die()
    {
        AudioClip clip = deathSound != null ? deathSound : hitSound;
        if (clip != null) AudioManager.PlaySound(clip, deathSound != null ? deathVolume : hitVolume);

        game.EndRun();      // Everything freezes
        deathTimer = 0f;    // The Game End panel opens after Death Delay
        onDied.Invoke();
    }

    // Uses real time (not the game's), so the flash, shake and death delay still finish after the game has ended
    private void Update()
    {
        float dt = Time.deltaTime;
        bool paused = game.CurrentState == GameMode2Game.State.Paused;

        // Blinking while safe (stops while paused)
        if (safeTimer > 0f && !paused)
        {
            safeTimer -= dt;
            bool show = safeTimer <= 0f || Mathf.FloorToInt(safeTimer * blinksPerSecond * 2f) % 2 == 0;
            player.SetVisible(show); // Ship and alien flicker together
        }

        UpdateGlow(dt);
        UpdateShake(dt);
        UpdateHeartPop(dt);

        if (deathTimer >= 0f)
        {
            deathTimer += dt;
            if (deathTimer >= deathDelay)
            {
                deathTimer = -1f;
                player.SetVisible(true);
                menu.Show(GameMode2Menu.Panel.End);
            }
        }
    }


    // EFFECTS

    private void UpdateGlow(float dt)
    {
        if (glow == null) return;
        if (glowTimer <= 0f)
        {
            if (glow.enabled) glow.enabled = false;
            return;
        }

        glowTimer -= dt;
        FitGlow();
        glow.enabled = true;
        Color c = glowColor;
        c.a = glowStrength * Mathf.Clamp01(glowTimer / Mathf.Max(0.01f, glowSeconds)); // Bright, then fades
        glow.color = c;
    }

    private void UpdateShake(float dt)
    {
        if (cameraToShake == null || shakeTimer <= 0f) return;

        shakeTimer -= dt;
        if (shakeTimer <= 0f)
        {
            cameraToShake.localPosition = cameraRestPosition;
            return;
        }
        float strength = shakeAmount * (shakeTimer / Mathf.Max(0.01f, shakeSeconds));
        Vector2 offset = Random.insideUnitCircle * strength;
        cameraToShake.localPosition = cameraRestPosition + new Vector3(offset.x, offset.y, 0f);
    }

    private void UpdateHeartPop(float dt)
    {
        if (poppingHeart < 0) return;

        heartPopTimer += dt;
        float p = Mathf.Clamp01(heartPopTimer / HeartPopSeconds);
        float s = 1f + 0.35f * Mathf.Sin(p * Mathf.PI); // 1 -> 1.35 -> 1
        hearts[poppingHeart].rectTransform.localScale = new Vector3(s, s, 1f);
        if (p >= 1f) poppingHeart = -1;
    }

    // The glow is a child sprite of the ship, drawn just behind it
    private void MakeGlow()
    {
        if (player == null) return;
        SpriteRenderer alien = player.GetComponent<SpriteRenderer>();

        GameObject child = new GameObject("HitGlow");
        child.transform.SetParent(player.transform, false);
        glow = child.AddComponent<SpriteRenderer>();
        glow.sprite = glowSprite != null ? glowSprite : GeneratedGlow();
        glow.sharedMaterial = alien.sharedMaterial;
        glow.sortingLayerID = alien.sortingLayerID;
        glow.sortingOrder = alien.sortingOrder - 1;
        glow.enabled = false;
    }

    // Centers and sizes the glow on the ship
    private void FitGlow()
    {
        Sprite alienSprite = player.SpriteRenderer.sprite;
        if (alienSprite == null || glow.sprite == null) return;

        Bounds bounds = alienSprite.bounds; // In the ship's own space
        Vector2 glowUnits = glow.sprite.bounds.size;
        // An oval the ship's shape, Glow Size times bigger, so it hugs the wide ship instead of a big circle
        float width = bounds.size.x * glowSize;
        float height = bounds.size.y * glowSize;
        glow.transform.localPosition = new Vector3(bounds.center.x, bounds.center.y, 0.01f);
        glow.transform.localScale = new Vector3(width / glowUnits.x, height / glowUnits.y, 1f);
    }

    // A white circle, solid in the middle and fading to nothing at the edge (same as HungerGlow's)
    private static Sprite GeneratedGlow()
    {
        if (generatedGlow != null) return generatedGlow;

        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        Vector2 middle = new Vector2(size * 0.5f, size * 0.5f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), middle) / middle.x;
                float alpha = Mathf.Clamp01(1f - distance);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha * alpha);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();

        generatedGlow = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return generatedGlow;
    }
}