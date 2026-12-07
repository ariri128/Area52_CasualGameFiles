using UnityEngine;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.U2D.Sprites;

/*
 * Gen 3 babies
 *   "Cut Sheets and Make Babies" button on each Mix Sheet file
*/

[CustomEditor(typeof(MixSheet))]
public class MixSheetEditor : Editor
{
    private const byte AlphaCutoff = 10;
    private const int Block = 4; // Pixels are checked in 4x4 blocks so it's fast and tiny gaps don't split a baby
    private const float PieceFraction = 0.15f; // Anything smaller than 15% of the biggest drawing is a loose bit, not a baby

    private const string MixSheetFolder = "Assets/Data/Aliens/MixSheets";

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();

        if (GUILayout.Button("Cut Sheets and Make Babies", GUILayout.Height(32)))
        {
            Build((MixSheet)target);
            AssetDatabase.SaveAssets();
        }
    }

    // ---------- One click for every sheet ----------

    // C (cells 1-7) and D (cells 8-14) for each body + fixed-feature pair, worked out from the art
    private static readonly Dictionary<string, string[]> Mixes = new Dictionary<string, string[]>
    {
        { "bloobus+dopper",   new[] { "whizzber", "niangaa" } },
        { "bloobus+niangaa",  new[] { "dopper",   "whizzber" } },
        { "bloobus+whizzber", new[] { "dopper",   "niangaa" } },
        { "dopper+bloobus",   new[] { "whizzber", "niangaa" } },
        { "dopper+niangaa",   new[] { "bloobus",  "whizzber" } },
        { "dopper+whizzber",  new[] { "bloobus",  "niangaa" } },
        { "niangaa+bloobus",  new[] { "whizzber", "dopper" } },
        { "niangaa+dopper",   new[] { "bloobus",  "whizzber" } },
        { "niangaa+whizzber", new[] { "bloobus",  "dopper" } },
        { "whizzber+bloobus", new[] { "niangaa",  "dopper" } },
        { "whizzber+dopper",  new[] { "niangaa",  "bloobus" } },
        { "whizzber+niangaa", new[] { "bloobus",  "dopper" } },
    };

    // alien_bloobusDopper_3eye_1  ->  body, fixed-from, feature
    private static readonly Regex SheetName = new Regex(
        @"^alien_(bloobus|dopper|niangaa|whizzber)(bloobus|dopper|niangaa|whizzber)_3(antennae|antenna|eyes|eye|legs|leg|mouths|mouth)_1$",
        RegexOptions.IgnoreCase);

    [MenuItem("Alien Apartments/Gen 3/Set Up And Build All Mix Sheets")]
    private static void BuildAll()
    {
        // The catalog (there should only be one)
        string[] catalogGuids = AssetDatabase.FindAssets("t:AlienCatalog");
        if (catalogGuids.Length == 0) { Debug.LogError("No AlienCatalog found in the project."); return; }
        AlienCatalog catalog = AssetDatabase.LoadAssetAtPath<AlienCatalog>(AssetDatabase.GUIDToAssetPath(catalogGuids[0]));
        if (catalogGuids.Length > 1) Debug.LogWarning($"More than one AlienCatalog found - using {catalog.name}.", catalog);

        // The four originals, found by name in the catalog
        Dictionary<string, AlienSpecies> originals = new Dictionary<string, AlienSpecies>();
        foreach (string key in new[] { "bloobus", "dopper", "niangaa", "whizzber" })
        {
            AlienSpecies found = catalog.species.FirstOrDefault(s => s != null && IsOriginal(s) &&
                (s.displayName.ToLower().StartsWith(key) || s.name.ToLower().Contains(key)));
            if (found == null)
            {
                Debug.LogError($"Couldn't find the original {key} in {catalog.name}. Check its Display Name.", catalog);
                return;
            }
            originals[key] = found;
        }

        // Every Gen 3 eyes-open sheet in the project
        List<string> sheetPaths = AssetDatabase.FindAssets("alien_ t:Texture2D")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => SheetName.IsMatch(Path.GetFileNameWithoutExtension(p)))
            .OrderBy(p => p)
            .ToList();
        if (sheetPaths.Count == 0) { Debug.LogError("No Gen 3 sheets found (alien_<body><fixed>_3<feature>_1.png)."); return; }

        EnsureFolder(MixSheetFolder);
        int built = 0;

        try
        {
            for (int i = 0; i < sheetPaths.Count; i++)
            {
                string path = sheetPaths[i];
                string fileName = Path.GetFileNameWithoutExtension(path);
                EditorUtility.DisplayProgressBar("Gen 3 babies", fileName, i / (float)sheetPaths.Count);

                Match m = SheetName.Match(fileName);
                string body = m.Groups[1].Value.ToLower();
                string fixedFrom = m.Groups[2].Value.ToLower();
                if (body == fixedFrom || !Mixes.TryGetValue(body + "+" + fixedFrom, out string[] mix))
                {
                    Debug.LogWarning($"{fileName}: don't know which aliens are mixed in, so it's skipped.");
                    continue;
                }

                // Makes (or reuses) this sheet's Mix Sheet file
                string sheetAssetPath = $"{MixSheetFolder}/MS_{fileName.Substring(6, fileName.Length - 8)}.asset";
                MixSheet mixSheet = AssetDatabase.LoadAssetAtPath<MixSheet>(sheetAssetPath);
                if (mixSheet == null)
                {
                    mixSheet = ScriptableObject.CreateInstance<MixSheet>();
                    AssetDatabase.CreateAsset(mixSheet, sheetAssetPath);
                }

                mixSheet.sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                string closedPath = path.Substring(0, path.Length - "_1.png".Length) + "_2.png";
                mixSheet.sheetEyesClosed = AssetDatabase.LoadAssetAtPath<Texture2D>(closedPath);
                mixSheet.bodyFrom = originals[body];
                mixSheet.fixedFrom = originals[fixedFrom];
                mixSheet.fixedSlot = SlotFromName(m.Groups[3].Value);
                mixSheet.firstMix = originals[mix[0]];
                mixSheet.secondMix = originals[mix[1]];
                mixSheet.catalog = catalog;

                // Known art fix: this sheet's cell 8 baby was drawn one spot to the right
                if (fileName.ToLower() == "alien_whizzberdopper_3eyes_1" && mixSheet.eyesOpenMoves.Count == 0)
                    mixSheet.eyesOpenMoves.Add(new CellMove { fromCell = 9, toCell = 8 });

                EditorUtility.SetDirty(mixSheet);
                Build(mixSheet);
                built++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        AssetDatabase.SaveAssets();
        int gen3 = catalog.species.Count(s => s != null && IsGen3(s));
        Debug.Log($"Gen 3 done: {built} sheets built. The catalog now has {gen3} Gen 3 babies. " +
                  "Next: on the Personality Table, right-click > Fill Rows From Catalog.", catalog);
    }

    private static TraitSlot SlotFromName(string feature)
    {
        feature = feature.ToLower();
        if (feature.StartsWith("antenna")) return TraitSlot.Antenna;
        if (feature.StartsWith("eye")) return TraitSlot.Eyes;
        if (feature.StartsWith("leg")) return TraitSlot.Legs;
        return TraitSlot.Mouth;
    }

    private static bool IsOriginal(AlienSpecies s)
    {
        TraitOrigins t = s.traitsFrom;
        return t == null || (t.body == null && t.antenna == null && t.eyes == null && t.mouth == null && t.legs == null);
    }

    // Traits from 3 or more different originals
    private static bool IsGen3(AlienSpecies s)
    {
        if (IsOriginal(s)) return false;
        HashSet<AlienSpecies> from = new HashSet<AlienSpecies>();
        foreach (TraitSlot slot in System.Enum.GetValues(typeof(TraitSlot))) from.Add(s.TraitOrigin(slot));
        return from.Count >= 3;
    }

    // ---------- One sheet ----------

    public static void Build(MixSheet mixSheet)
    {
        if (mixSheet.sheet == null || mixSheet.bodyFrom == null || mixSheet.fixedFrom == null ||
            mixSheet.firstMix == null || mixSheet.secondMix == null)
        {
            Debug.LogError("Mix Sheet needs Sheet, Body From, Fixed From, First Mix and Second Mix filled in.", mixSheet);
            return;
        }
        if (MixSheet.ChangingSlots(mixSheet.fixedSlot) == null)
        {
            Debug.LogError("Fixed Slot can't be Body - pick Antenna, Eyes, Mouth or Legs.", mixSheet);
            return;
        }

        Dictionary<int, Sprite> open = CutSheet(mixSheet.sheet, mixSheet, mixSheet.eyesOpenMoves);
        if (open == null) return;

        Dictionary<int, Sprite> closed = null;
        if (mixSheet.sheetEyesClosed != null)
        {
            closed = CutSheet(mixSheet.sheetEyesClosed, mixSheet, mixSheet.eyesClosedMoves);
            if (closed != null && !open.Keys.OrderBy(k => k).SequenceEqual(closed.Keys.OrderBy(k => k)))
                Debug.LogWarning($"{mixSheet.sheet.name} has babies in cells {string.Join(", ", open.Keys.OrderBy(k => k))} but " +
                                 $"{mixSheet.sheetEyesClosed.name} has them in {string.Join(", ", closed.Keys.OrderBy(k => k))}. " +
                                 "Add a Cell Move so they match.", mixSheet);
        }

        string sheetTag = $"{Clean(mixSheet.bodyFrom.displayName)}{Clean(mixSheet.fixedFrom.displayName)}{mixSheet.fixedSlot}";
        int made = 0, updated = 0, skipped = 0;

        foreach (int cell in open.Keys.OrderBy(k => k))
        {
            TraitOrigins traits = mixSheet.TraitsForCell(cell);
            if (traits == null)
            {
                Debug.LogWarning($"{mixSheet.sheet.name}: there's a drawing in cell {cell}, which isn't on the guide, so it's skipped.", mixSheet);
                continue;
            }

            string fileName = $"AS_{sheetTag}_{cell:00}";
            AlienSpecies baby = FindBaby(fileName, mixSheet.outputFolder);

            // The guide's "repeating sprites": some cells are the same alien as one already in the catalog
            // Only one copy goes in the catalog so the shop and breeding odds don't count it twice
            AlienSpecies twin = FindTwin(traits, mixSheet.catalog, baby);
            if (twin != null)
            {
                skipped++;
                continue;
            }

            bool isNew = baby == null;
            if (isNew) baby = ScriptableObject.CreateInstance<AlienSpecies>();

            baby.displayName = $"{mixSheet.bodyFrom.displayName} x {mixSheet.fixedFrom.displayName} {mixSheet.fixedSlot} {cell}";
            baby.sprite = open[cell];
            if (closed != null && closed.TryGetValue(cell, out Sprite eyesClosed)) baby.spriteEyesClosed = eyesClosed;
            baby.traitsFrom = traits;

            // Common / Rare / UltraRare folder, worked out from the traits the same way the game does
            string folder = $"{mixSheet.outputFolder}/{baby.OverallRarity}";
            EnsureFolder(folder);
            string assetPath = $"{folder}/{fileName}.asset";

            if (isNew)
            {
                AssetDatabase.CreateAsset(baby, assetPath);
                made++;
            }
            else
            {
                string currentPath = AssetDatabase.GetAssetPath(baby);
                if (currentPath != assetPath) AssetDatabase.MoveAsset(currentPath, assetPath);
                EditorUtility.SetDirty(baby);
                updated++;
            }

            if (mixSheet.catalog != null && !mixSheet.catalog.species.Contains(baby))
                mixSheet.catalog.species.Add(baby);
        }

        if (mixSheet.catalog != null) EditorUtility.SetDirty(mixSheet.catalog);

        Debug.Log($"{mixSheet.sheet.name}: {made} babies made, {updated} updated, {skipped} skipped as repeats." +
                  (mixSheet.catalog == null ? " No catalog set, so they weren't added to one." : ""), mixSheet);
    }

    // The baby file from an earlier cut, in whichever rarity folder it ended up in
    private static AlienSpecies FindBaby(string fileName, string outputFolder)
    {
        if (!AssetDatabase.IsValidFolder(outputFolder)) return null;
        foreach (string guid in AssetDatabase.FindAssets($"{fileName} t:AlienSpecies", new[] { outputFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) == fileName)
                return AssetDatabase.LoadAssetAtPath<AlienSpecies>(path);
        }
        return null;
    }

    // Another alien in the catalog with exactly these traits (not counting this baby itself)
    private static AlienSpecies FindTwin(TraitOrigins traits, AlienCatalog catalog, AlienSpecies self)
    {
        if (catalog == null) return null;
        TraitSlot[] slots = { TraitSlot.Body, TraitSlot.Antenna, TraitSlot.Eyes, TraitSlot.Mouth, TraitSlot.Legs };

        foreach (AlienSpecies other in catalog.species)
        {
            if (other == null || other == self) continue;
            bool same = true;
            foreach (TraitSlot slot in slots)
            {
                if (other.TraitOrigin(slot) != traits.Get(slot)) { same = false; break; }
            }
            if (same) return other;
        }
        return null;
    }

    // ---------- Cutting ----------

    // Cuts one sheet and returns cell number -> sprite
    public static Dictionary<int, Sprite> CutSheet(Texture2D sheet, MixSheet settings, List<CellMove> moves)
    {
        string sheetPath = AssetDatabase.GetAssetPath(sheet);
        TextureImporter importer = AssetImporter.GetAtPath(sheetPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError($"{sheetPath} isn't an image Unity can import.", settings);
            return null;
        }

        // Import settings (same as the Gen 2 tool)
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = settings.pixelsPerUnit;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 4096; // Keeps the sheet full size so the cuts line up
        importer.SaveAndReimport();

        // Reads the original PNG (row 0 is the BOTTOM of the picture, same as Unity's sprite rects)
        Texture2D pixelsSource = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        pixelsSource.LoadImage(File.ReadAllBytes(sheetPath));
        int width = pixelsSource.width;
        int height = pixelsSource.height;
        Color32[] pixels = pixelsSource.GetPixels32();
        Object.DestroyImmediate(pixelsSource);

        List<Drawing> drawings = FindDrawings(pixels, width, height);

        // Which cell each baby is in
        float cellWidth = width / (float)settings.columns;
        float cellHeight = height / (float)settings.rows;
        Dictionary<int, Drawing> byCell = new Dictionary<int, Drawing>();
        foreach (Drawing drawing in drawings)
        {
            int column = Mathf.Clamp(Mathf.FloorToInt(drawing.centreX / cellWidth), 0, settings.columns - 1);
            int rowFromTop = settings.rows - 1 - Mathf.Clamp(Mathf.FloorToInt(drawing.centreY / cellHeight), 0, settings.rows - 1);
            int cell = rowFromTop * settings.columns + column;
            if (moves != null)
                foreach (CellMove move in moves)
                    if (move.fromCell == cell) { cell = move.toCell; break; }

            if (byCell.TryGetValue(cell, out Drawing other))
            {
                Debug.LogWarning($"{sheet.name}: two drawings landed in cell {cell}, so only the bigger one is kept. " +
                                 "Check this sheet in the Sprite Editor.", settings);
                if (other.pixelCount >= drawing.pixelCount) continue;
            }
            byCell[cell] = drawing;
        }

        SpriteDataProviderFactories factories = new SpriteDataProviderFactories();
        factories.Init();
        ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();

        // Reuses the old IDs so anything already using these sprites keeps working after a re-cut
        Dictionary<string, SpriteRect> oldRects = new Dictionary<string, SpriteRect>();
        foreach (SpriteRect old in provider.GetSpriteRects())
            if (!oldRects.ContainsKey(old.name)) oldRects.Add(old.name, old);

        List<SpriteRect> rects = new List<SpriteRect>();
        Dictionary<int, string> spriteNames = new Dictionary<int, string>();
        foreach (KeyValuePair<int, Drawing> entry in byCell.OrderBy(e => e.Key))
        {
            Drawing d = entry.Value;
            int minX = Mathf.Max(0, d.minX - 2);
            int minY = Mathf.Max(0, d.minY - 2);
            int maxX = Mathf.Min(width - 1, d.maxX + 2);
            int maxY = Mathf.Min(height - 1, d.maxY + 2);

            string spriteName = $"{sheet.name}_{entry.Key}";
            SpriteRect rect = oldRects.TryGetValue(spriteName, out SpriteRect existing)
                ? existing
                : new SpriteRect { spriteID = GUID.Generate() };

            rect.name = spriteName;
            rect.rect = new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
            rect.alignment = SpriteAlignment.BottomCenter; // Stands on its feet
            rect.pivot = new Vector2(0.5f, 0f);
            rects.Add(rect);
            spriteNames[entry.Key] = spriteName;
        }

        provider.SetSpriteRects(rects.ToArray());

        ISpriteNameFileIdDataProvider nameIds = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        if (nameIds != null)
            nameIds.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));

        provider.Apply();
        importer.SaveAndReimport();

        Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        foreach (Sprite sprite in AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>())
            sprites[sprite.name] = sprite;

        Dictionary<int, Sprite> result = new Dictionary<int, Sprite>();
        foreach (KeyValuePair<int, string> entry in spriteNames)
            if (sprites.TryGetValue(entry.Value, out Sprite sprite)) result[entry.Key] = sprite;

        return result;
    }

    private class Drawing
    {
        public int minX, minY, maxX, maxY; // In pixels
        public float centreX, centreY; // Middle of the drawing (weighted by how much is drawn where), in pixels
        public int pixelCount;
    }

    // Groups touching 4x4 blocks into drawings, then joins loose bits to the nearest real baby
    private static List<Drawing> FindDrawings(Color32[] pixels, int width, int height)
    {
        int blocksWide = Mathf.CeilToInt(width / (float)Block);
        int blocksHigh = Mathf.CeilToInt(height / (float)Block);
        int[] counts = new int[blocksWide * blocksHigh];

        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (pixels[y * width + x].a > AlphaCutoff)
                    counts[(y / Block) * blocksWide + (x / Block)]++;

        int[] group = new int[counts.Length]; // 0 = not visited yet
        List<Drawing> found = new List<Drawing>();
        Queue<int> queue = new Queue<int>();

        for (int start = 0; start < counts.Length; start++)
        {
            if (counts[start] == 0 || group[start] != 0) continue;

            Drawing d = new Drawing { minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1 };
            double sumX = 0, sumY = 0;
            int id = found.Count + 1;
            group[start] = id;
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                int b = queue.Dequeue();
                int bx = b % blocksWide, by = b / blocksWide;
                int n = counts[b];

                d.pixelCount += n;
                sumX += (bx * Block + Block * 0.5) * n;
                sumY += (by * Block + Block * 0.5) * n;
                d.minX = Mathf.Min(d.minX, bx * Block);
                d.minY = Mathf.Min(d.minY, by * Block);
                d.maxX = Mathf.Max(d.maxX, Mathf.Min(width - 1, bx * Block + Block - 1));
                d.maxY = Mathf.Max(d.maxY, Mathf.Min(height - 1, by * Block + Block - 1));

                // The 8 blocks around this one
                for (int oy = -1; oy <= 1; oy++)
                {
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int nx = bx + ox, ny = by + oy;
                        if (nx < 0 || ny < 0 || nx >= blocksWide || ny >= blocksHigh) continue;
                        int nb = ny * blocksWide + nx;
                        if (counts[nb] == 0 || group[nb] != 0) continue;
                        group[nb] = id;
                        queue.Enqueue(nb);
                    }
                }
            }

            d.centreX = (float)(sumX / d.pixelCount);
            d.centreY = (float)(sumY / d.pixelCount);
            found.Add(d);
        }

        if (found.Count == 0) return found;

        int biggest = found.Max(d => d.pixelCount);
        List<Drawing> babies = found.Where(d => d.pixelCount >= biggest * PieceFraction).ToList();
        List<Drawing> bits = found.Where(d => d.pixelCount < biggest * PieceFraction).ToList();

        // Loose bits stretch the box of the closest baby (its centre stays the same)
        foreach (Drawing bit in bits)
        {
            Drawing closest = null;
            float best = float.MaxValue;
            foreach (Drawing baby in babies)
            {
                float dx = Mathf.Max(baby.minX - bit.centreX, 0f, bit.centreX - baby.maxX);
                float dy = Mathf.Max(baby.minY - bit.centreY, 0f, bit.centreY - baby.maxY);
                float distance = dx + dy;
                if (distance < best) { best = distance; closest = baby; }
            }
            if (closest == null) continue;

            closest.minX = Mathf.Min(closest.minX, bit.minX);
            closest.minY = Mathf.Min(closest.minY, bit.minY);
            closest.maxX = Mathf.Max(closest.maxX, bit.maxX);
            closest.maxY = Mathf.Max(closest.maxY, bit.maxY);
        }

        return babies;
    }

    // ---------- Helpers ----------

    private static string Clean(string name)
    {
        return new string(name.Where(char.IsLetterOrDigit).ToArray());
    }

    // Makes every folder in the path that doesn't exist yet
    private static void EnsureFolder(string folder)
    {
        string[] parts = folder.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}