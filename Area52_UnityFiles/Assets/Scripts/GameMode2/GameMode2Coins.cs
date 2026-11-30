using UnityEngine;
using System.Collections.Generic;
using TMPro;
using UnityEngine.Events;

/*
 * The coins in game mode 2
 * Coins come in with the furniture waves, in the middle of the gaps (always open space), off the right side of the screen
 * Each coin spins in place while it moves left at the same speed as the furniture
 * Early on only a few gaps get a coin; over Ramp Seconds more of them do - but never more than Max Coins On Screen at once
 * Touching a coin collects it: it pops, plays a sound, and adds to this run's coins (Coin Value each)
 * This run's coins are kept here - the Pause / Game End panels show them and put them in the wallet
 * Goes on the GameMode2 object. Makes the coins itself, no prefab needed
*/

public class GameMode2Coins : MonoBehaviour
{
    [Header("Parts")]
    [SerializeField] private GameMode2Game game;
    [SerializeField] private GameMode2Player player;
    [SerializeField] private GameMode2FurnitureSpawner furniture;
    [Tooltip("Empty child of GameMode2 the coins are put under (\"Coins\").")]
    [SerializeField] private Transform holder;

    [Header("Look")]
    [SerializeField] private Sprite coinSprite;
    [Tooltip("Optional. Empty = Unity's default sprite material.")]
    [SerializeField] private Material coinMaterial;
    [Tooltip("How big a coin is (units).")]
    [SerializeField] private float coinSize = 0.9f;
    [Tooltip("Spin speed (degrees per second) - turns around its up axis like a coin spinning on a table.")]
    [SerializeField] private float spinSpeed = 220f;
    [Tooltip("Seconds the pop takes when it's collected.")]
    [SerializeField] private float popSeconds = 0.2f;
    [Tooltip("How much bigger it gets as it pops.")]
    [SerializeField] private float popScale = 1.8f;

    [Header("How many (start -> after Ramp Seconds)")]
    [SerializeField] private float rampSeconds = 90f;
    [Tooltip("Chance each gap in a wave gets a coin at the start.")]
    [Range(0f, 1f)] [SerializeField] private float startChance = 0.25f;
    [Range(0f, 1f)] [SerializeField] private float endChance = 0.7f;
    [Tooltip("Never more than this many coins on screen at once.")]
    [Min(1)] [SerializeField] private int maxCoinsOnScreen = 5;

    [Header("Value")]
    [Tooltip("Wallet coins each collected coin is worth.")]
    [SerializeField] private int coinValue = 5;
    [Tooltip("How close the ship has to get, compared with the coin's size. 1 = touching.")]
    [SerializeField] private float pickupReach = 1f;
    [Tooltip("The ship's pickup shape, compared with its picture. 0.85 = nearly the whole ship.")]
    [SerializeField] private float shipPickupSize = 0.85f;

    [Header("In-game counter (optional)")]
    [Tooltip("Shows this run's coins while playing.")]
    [SerializeField] private TMP_Text counterText;
    [Tooltip("Bumps bigger for a moment on each pickup. Usually the counter's parent.")]
    [SerializeField] private RectTransform counterBump;

    [Header("Sound")]
    [Tooltip("Plays on every pickup. Can be left empty for now.")]
    [SerializeField] private AudioClip pickupSound;
    [Range(0f, 1f)] [SerializeField] private float pickupVolume = 0.8f;

    // Fires on every pickup, with this run's new total
    public UnityEvent<int> onCollected = new UnityEvent<int>();

    // Wallet coins collected this run (already multiplied by Coin Value)
    public int CoinsCollected { get; private set; }

    private class Coin
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public float popTimer = -1f; // -1 = not collected yet
    }

    private readonly List<Coin> live = new List<Coin>();
    private float bumpTimer;
    private const float BumpSeconds = 0.15f;

    private void Awake()
    {
        game.onRunStarted.AddListener(ResetRun);
        game.onRunStopped.AddListener(Clear);
    }

    private void OnEnable() => furniture.WaveSpawned += OnWaveSpawned;
    private void OnDisable() => furniture.WaveSpawned -= OnWaveSpawned;

    private void ResetRun()
    {
        Clear();
        CoinsCollected = 0;
        RefreshCounter();
    }

    private void Clear()
    {
        foreach (Coin coin in live)
            if (coin.transform != null) Destroy(coin.transform.gameObject);
        live.Clear();
    }


    // SPAWNING

    private void OnWaveSpawned(float x, float[] gapMiddles)
    {
        float t = rampSeconds > 0f ? Mathf.Clamp01(game.Elapsed / rampSeconds) : 1f;
        float chance = Mathf.Lerp(startChance, endChance, t);

        foreach (float y in gapMiddles)
        {
            if (CountOnScreen() >= maxCoinsOnScreen) return;
            if (Random.value <= chance) Spawn(new Vector3(x, y, 0f));
        }
    }

    private int CountOnScreen()
    {
        int count = 0;
        foreach (Coin coin in live)
            if (coin.popTimer < 0f) count++;
        return count;
    }

    private void Spawn(Vector3 localPosition)
    {
        if (coinSprite == null)
        {
            Debug.LogWarning("GameMode2Coins: no Coin Sprite set.", this);
            return;
        }

        GameObject coinObject = new GameObject("Coin");
        coinObject.transform.SetParent(holder != null ? holder : transform, false);
        coinObject.transform.localPosition = localPosition;
        coinObject.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f); // Not all in step

        SpriteRenderer sprite = coinObject.AddComponent<SpriteRenderer>();
        sprite.sprite = coinSprite;
        if (coinMaterial != null) sprite.sharedMaterial = coinMaterial;
        if (player.SpriteRenderer != null)
        {
            sprite.sortingLayerID = player.SpriteRenderer.sortingLayerID;
            sprite.sortingOrder = player.SpriteRenderer.sortingOrder - 1; // Behind the alien
        }

        float scale = coinSize / Mathf.Max(0.0001f, coinSprite.bounds.size.y);
        coinObject.transform.localScale = new Vector3(scale, scale, 1f);

        live.Add(new Coin { transform = coinObject.transform, renderer = sprite });
    }


    // MOVING AND COLLECTING

    private void Update()
    {
        if (bumpTimer > 0f) UpdateBump();
        if (!game.IsPlaying) return;

        float dt = game.DeltaTime;
        float leftEdge = game.Area.xMin - coinSize * 2f;
        player.GetHitLine(shipPickupSize, out Vector3 lineStart, out Vector3 lineEnd, out float shipRadius);

        for (int i = live.Count - 1; i >= 0; i--)
        {
            Coin coin = live[i];
            if (coin.transform == null) { live.RemoveAt(i); continue; }

            // Popping after being collected
            if (coin.popTimer >= 0f)
            {
                coin.popTimer += dt;
                float p = popSeconds > 0f ? Mathf.Clamp01(coin.popTimer / popSeconds) : 1f;
                float baseScale = coinSize / Mathf.Max(0.0001f, coinSprite.bounds.size.y);
                float s = baseScale * Mathf.Lerp(1f, popScale, p);
                coin.transform.localScale = new Vector3(s, s, 1f);
                Color c = coin.renderer.color;
                c.a = 1f - p;
                coin.renderer.color = c;

                if (p >= 1f)
                {
                    Destroy(coin.transform.gameObject);
                    live.RemoveAt(i);
                }
                continue;
            }

            // Moving left with the furniture, spinning in place
            coin.transform.localPosition += Vector3.left * furniture.Speed * dt;
            coin.transform.Rotate(0f, spinSpeed * dt, 0f, Space.Self);

            if (coin.transform.localPosition.x < leftEdge)
            {
                Destroy(coin.transform.gameObject);
                live.RemoveAt(i);
                continue;
            }

            // Touching the ship?
            float reach = shipRadius + coinSize * 0.5f * pickupReach;
            Vector3 coinPoint = coin.transform.position;
            coinPoint.z = lineStart.z;
            if (GameMode2Player.DistanceToLine(coinPoint, lineStart, lineEnd) <= reach) Collect(coin);
        }
    }

    private void Collect(Coin coin)
    {
        coin.popTimer = 0f;
        coin.transform.localRotation = Quaternion.identity; // Pops facing the player

        CoinsCollected += coinValue;
        RefreshCounter();
        bumpTimer = BumpSeconds;

        if (pickupSound != null) AudioManager.PlaySound(pickupSound, pickupVolume);
        onCollected.Invoke(CoinsCollected);
    }


    // COUNTER

    private void RefreshCounter()
    {
        if (counterText != null) counterText.text = CoinsCollected.ToString();
    }

    private void UpdateBump()
    {
        bumpTimer -= Time.deltaTime;
        if (counterBump == null) return;

        float p = 1f - Mathf.Clamp01(bumpTimer / BumpSeconds); // 0 -> 1
        float s = 1f + 0.25f * Mathf.Sin(p * Mathf.PI);          // 1 -> 1.25 -> 1
        counterBump.localScale = new Vector3(s, s, 1f);
    }
}