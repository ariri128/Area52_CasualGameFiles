using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Events;

/*
 * Sends floating furniture in from the right side of the screen in game mode 2
 *
 * How the course is built:
 *   The screen's height is split into lanes. Every few units a "wave" comes in: a column of furniture, one piece per lane,
 *   with TWO gaps in it (each Gap Lanes tall) that are never next to each other, so there are always 2 ways through
 *   Each new wave's gaps are only moved as far as the player can fly before the wave arrives, so the gaps are always reachable
 *   Lanes outside the gaps get a piece or stay empty at random, so no two runs are the same
 *   Over Ramp Seconds the furniture gets faster, the waves get closer, and fewer lanes are left empty
 *
 * Also checks whether the alien touches a piece - each piece can only hit once (onPlayerHit)
 * Goes on the GameMode2 object. Everything moves with the game's DeltaTime, so it all freezes while paused
*/

public class GameMode2FurnitureSpawner : MonoBehaviour
{
    [Header("Parts")]
    [SerializeField] private GameMode2Game game;
    [SerializeField] private GameMode2Player player;
    [Tooltip("The Furniture Catalog. Every piece in it with a prefab can float past.")]
    [SerializeField] private FurnitureCatalog catalog;
    [Tooltip("Empty child of GameMode2 the pieces are put under (\"Obstacles\").")]
    [SerializeField] private Transform holder;

    [Header("Lanes")]
    [Tooltip("Roughly how tall one lane is (units). The screen is split into as many as fit (it needs at least 5).")]
    [SerializeField] private float laneHeight = 1.6f;
    [Tooltip("How many lanes each gap is. 2 lanes is about 3.2 units - room for the alien with some space.")]
    [Min(1)] [SerializeField] private int gapLanes = 2;
    [Tooltip("Smallest number of blocked lanes between the two gaps, so they're really 2 different ways through.")]
    [Min(1)] [SerializeField] private int lanesBetweenGaps = 1;
    [Tooltip("Bottom lanes that never get a gap (or a coin). Falling to the bottom kills the alien, so a gap down there isn't a real way through.")]
    [Min(0)] [SerializeField] private int bottomLanesWithoutGaps = 1;
    [Tooltip("How much of its lane a piece fills (corner to corner).")]
    [Range(0.5f, 1f)] [SerializeField] private float sizeInLane = 0.95f;
    [Tooltip("Random size change per piece: 0.15 = up to 15% smaller.")]
    [Range(0f, 0.5f)] [SerializeField] private float sizeVariation = 0.15f;
    [Tooltip("Random left/right shift per piece, so a wave isn't a perfectly straight line.")]
    [SerializeField] private float staggerX = 0.6f;

    [Header("Difficulty (start -> after Ramp Seconds)")]
    [Tooltip("Seconds it takes to go from the start values to the end values.")]
    [SerializeField] private float rampSeconds = 90f;
    [SerializeField] private float startSpeed = 4f;
    [SerializeField] private float endSpeed = 8f;
    [Tooltip("Distance between waves (units).")]
    [SerializeField] private float startSpacing = 7f;
    [SerializeField] private float endSpacing = 4.5f;
    [Tooltip("Chance each lane outside the gaps gets a piece.")]
    [Range(0f, 1f)] [SerializeField] private float startFill = 0.6f;
    [Range(0f, 1f)] [SerializeField] private float endFill = 0.95f;

    [Header("Spin (degrees per second - keep it VERY slow)")]
    [SerializeField] private float minSpin = 6f;
    [SerializeField] private float maxSpin = 18f;

    [Header("Fairness")]
    [Tooltip("How fast we assume the player can move up or down between waves (units per second). " +
             "Lower = the gaps move less from wave to wave.")]
    [SerializeField] private float playerReachSpeed = 4f;
    [Tooltip("The ship's hit shape, compared with its picture. 0.7 = a bit inside its picture.")]
    [SerializeField] private float playerHitSize = 0.7f;
    [Tooltip("Shrinks each piece's hit box a little, so near misses count as misses.")]
    [Range(0.5f, 1f)] [SerializeField] private float obstacleHitShrink = 0.85f;

    [Header("Testing")]
    [Tooltip("Prints every hit in the Console.")]
    [SerializeField] private bool logHits = true;
    [Tooltip("Draws the hit boxes in the Scene view during Play.")]
    [SerializeField] private bool showHitBoxes = true;

    // Fires when the alien touches a piece (once per piece)
    public UnityEvent<GameMode2Obstacle> onPlayerHit = new UnityEvent<GameMode2Obstacle>();

    // Fires for every wave: where it came in (x, in GameMode2's space) and the middle height of each of its gaps
    // The coins (step 7) use this to go in the gaps
    public event System.Action<float, float[]> WaveSpawned;

    // How fast everything is moving left right now (coins move at the same speed)
    public float Speed { get; private set; }
    public float LaneHeightUsed => laneSize;

    private readonly List<GameMode2Obstacle> live = new List<GameMode2Obstacle>();
    private float spacing;
    private float fill;
    private float distanceSinceWave;
    private int laneCount;
    private float laneSize;
    private int gapA, gapB; // Bottom lane of each gap

    private void Awake()
    {
        game.onRunStarted.AddListener(ResetCourse);
        game.onRunStopped.AddListener(Clear);
    }

    private void Update()
    {
        if (!game.IsPlaying) return;
        float dt = game.DeltaTime;

        UpdateDifficulty();

        // Move everything, and remove what's gone off the left side
        float leftEdge = game.Area.xMin - laneSize * 2f;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            GameMode2Obstacle piece = live[i];
            if (piece == null) { live.RemoveAt(i); continue; }

            piece.Tick(dt, Speed);
            if (piece.transform.localPosition.x < leftEdge)
            {
                Destroy(piece.gameObject);
                live.RemoveAt(i);
            }
        }

        // A new wave every Spacing units
        distanceSinceWave += Speed * dt;
        if (distanceSinceWave >= spacing)
        {
            distanceSinceWave -= spacing;
            SpawnWave();
        }

        CheckHits();
    }

    private void UpdateDifficulty()
    {
        float t = rampSeconds > 0f ? Mathf.Clamp01(game.Elapsed / rampSeconds) : 1f;
        Speed = Mathf.Lerp(startSpeed, endSpeed, t);
        spacing = Mathf.Lerp(startSpacing, endSpacing, t);
        fill = Mathf.Lerp(startFill, endFill, t);
    }


    // COURSE

    private void ResetCourse()
    {
        Clear();
        UpdateDifficulty();

        // Lanes: as many as fit, stretched to fill the screen exactly
        int lanesNeeded = bottomLanesWithoutGaps + gapLanes * 2 + lanesBetweenGaps;
        laneCount = Mathf.Max(lanesNeeded, Mathf.FloorToInt(game.Area.height / Mathf.Max(0.1f, laneHeight)));
        laneSize = game.Area.height / laneCount;

        // First gaps: anywhere they fit
        gapA = Random.Range(MinGapStart, laneCount - gapLanes + 1);
        gapB = gapA;
        for (int tries = 0; tries < 50 && !GapsValid(gapA, gapB); tries++)
            gapB = Random.Range(MinGapStart, laneCount - gapLanes + 1);
        if (!GapsValid(gapA, gapB)) { gapA = MinGapStart; gapB = laneCount - gapLanes; } // Lowest allowed and top always works

        distanceSinceWave = spacing; // First wave comes in straight away (it starts off screen)
    }

    private void Clear()
    {
        foreach (GameMode2Obstacle piece in live)
            if (piece != null) Destroy(piece.gameObject);
        live.Clear();
    }

    // Lowest lane a gap can start in
    private int MinGapStart => Mathf.Clamp(bottomLanesWithoutGaps, 0, Mathf.Max(0, laneCount - gapLanes));

    private bool GapsValid(int a, int b)
    {
        int low = Mathf.Min(a, b), high = Mathf.Max(a, b);
        return high - (low + gapLanes) >= lanesBetweenGaps; // Enough blocked lanes between them
    }

    private void MoveGaps()
    {
        // How many lanes the player can cover before the next wave arrives
        float secondsBetweenWaves = spacing / Mathf.Max(0.1f, Speed);
        int reach = Mathf.Max(1, Mathf.FloorToInt(secondsBetweenWaves * playerReachSpeed / laneSize));
        int maxStart = laneCount - gapLanes;

        for (int tries = 0; tries < 30; tries++)
        {
            int a = Mathf.Clamp(gapA + Random.Range(-reach, reach + 1), MinGapStart, maxStart);
            int b = Mathf.Clamp(gapB + Random.Range(-reach, reach + 1), MinGapStart, maxStart);
            if (GapsValid(a, b))
            {
                gapA = a;
                gapB = b;
                return;
            }
        }
        // Nothing found: the gaps stay where they were (still fair)
    }

    private bool IsInGap(int lane)
    {
        return (lane >= gapA && lane < gapA + gapLanes) || (lane >= gapB && lane < gapB + gapLanes);
    }

    private void SpawnWave()
    {
        if (catalog == null || catalog.furniture.Count == 0)
        {
            Debug.LogWarning("GameMode2FurnitureSpawner: fill in Catalog (the Furniture Catalog).", this);
            return;
        }

        MoveGaps();

        Rect area = game.Area;
        float spawnX = area.xMax + laneSize * 1.5f; // Just off the right side

        for (int lane = 0; lane < laneCount; lane++)
        {
            if (IsInGap(lane) || Random.value > fill) continue;

            GameObject model = PickRandomPrefab();
            if (model == null) continue;

            float size = laneSize * sizeInLane * (1f - Random.Range(0f, sizeVariation));
            float roomToMove = (laneSize - size) * 0.5f; // Moved up/down a little, but never out of its lane
            float y = area.yMin + (lane + 0.5f) * laneSize + Random.Range(-roomToMove, roomToMove);
            float x = spawnX + Random.Range(-staggerX, staggerX);

            GameObject pieceObject = new GameObject("Obstacle");
            pieceObject.transform.SetParent(holder != null ? holder : transform, false);
            pieceObject.transform.localPosition = new Vector3(x, y, 0f);

            GameMode2Obstacle piece = pieceObject.AddComponent<GameMode2Obstacle>();
            piece.Setup(model, size, minSpin, maxSpin);
            live.Add(piece);
        }

        float[] gapMiddles =
        {
            area.yMin + (gapA + gapLanes * 0.5f) * laneSize,
            area.yMin + (gapB + gapLanes * 0.5f) * laneSize,
        };
        WaveSpawned?.Invoke(spawnX, gapMiddles);
    }


    // A random piece from the catalog (skips any data file without a prefab)
    private GameObject PickRandomPrefab()
    {
        for (int i = 0; i < 10; i++)
        {
            FurnitureDefinition definition = catalog.furniture[Random.Range(0, catalog.furniture.Count)];
            if (definition != null && definition.prefab != null) return definition.prefab;
        }
        return null;
    }


    // HITS

    // The ship's hit shape is a line with a radius - checked as a row of overlapping balls along that line
    private bool ShipTouches(GameMode2Obstacle piece)
    {
        player.GetHitLine(playerHitSize, out Vector3 start, out Vector3 end, out float radius);
        float length = Vector3.Distance(start, end);
        int steps = Mathf.Max(1, Mathf.CeilToInt(length / Mathf.Max(0.05f, radius)));

        for (int i = 0; i <= steps; i++)
        {
            Vector3 point = Vector3.Lerp(start, end, i / (float)steps);
            if (piece.Touches(point, radius, obstacleHitShrink)) return true;
        }
        return false;
    }

    private void CheckHits()
    {
        foreach (GameMode2Obstacle piece in live)
        {
            if (piece == null || piece.HasHit) continue;
            if (!ShipTouches(piece)) continue;

            piece.HasHit = true;
            if (logHits) Debug.Log($"GM2: hit {piece.transform.GetChild(0).name}", piece);
            onPlayerHit.Invoke(piece);
        }
    }

    private void OnDrawGizmos()
    {
        if (!showHitBoxes || !Application.isPlaying) return;

        Gizmos.color = Color.red;
        foreach (GameMode2Obstacle piece in live)
        {
            if (piece == null) continue;
            Gizmos.matrix = piece.transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, piece.HalfExtents * 2f * obstacleHitShrink);
        }

        if (player != null && player.gameObject.activeInHierarchy && player.SpriteRenderer != null)
        {
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.color = Color.green;
            player.GetHitLine(playerHitSize, out Vector3 start, out Vector3 end, out float radius);
            Gizmos.DrawWireSphere(start, radius);
            Gizmos.DrawWireSphere(end, radius);
            Gizmos.DrawLine(start + Vector3.up * radius, end + Vector3.up * radius);
            Gizmos.DrawLine(start - Vector3.up * radius, end - Vector3.up * radius);
        }
    }
}