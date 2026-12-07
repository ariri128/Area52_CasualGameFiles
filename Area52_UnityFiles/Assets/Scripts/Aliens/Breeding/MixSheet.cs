using UnityEngine;
using System.Collections.Generic;

/*
 * Describes one Gen 3 sheet of pre-drawn babies, laid out the way the Alien Variations Guide (Gen 3 tab) says:
 *   Body A + one fixed feature from B on every baby
 *   Cells 1-7:  the other three features swapped for C's, one at a time, then in pairs, then all three
 *   Cells 8-14: the same again with D's features
*/

[System.Serializable]
public class CellMove
{
    [Tooltip("The cell the tool put the drawing in.")]
    public int fromCell;
    [Tooltip("The cell it really belongs in.")]
    public int toCell;
}

[CreateAssetMenu(menuName = "Alien Apartments/Mix Sheet (Gen 3+)", fileName = "MS_NewSheet")]
public class MixSheet : ScriptableObject
{
    [Tooltip("The sheet PNG with the eyes open (the _1 file).")]
    public Texture2D sheet;

    [Tooltip("The matching eyes-closed sheet (the _2 file). Cut the same way so each baby gets both poses.")]
    public Texture2D sheetEyesClosed;

    [Header("Who's on the sheet (letters from the Variations Guide)")]
    [Tooltip("A - the original whose BODY every baby has. First word of the file name.")]
    public AlienSpecies bodyFrom;

    [Tooltip("Which feature is the same on every baby. Last part of the file name (3eye = Eyes, 3leg = Legs...).")]
    public TraitSlot fixedSlot = TraitSlot.Eyes;

    [Tooltip("B - the original that fixed feature comes from. Second word of the file name.")]
    public AlienSpecies fixedFrom;

    [Tooltip("C - the original mixed in on cells 1-7 (top row and the left of the middle row).")]
    public AlienSpecies firstMix;

    [Tooltip("D - the original mixed in on cells 8-14 (right of the middle row and the bottom row).")]
    public AlienSpecies secondMix;

    [Tooltip("Babies are added to this catalog.")]
    public AlienCatalog catalog;

    [Header("Sheet")]
    public int columns = 5;
    public int rows = 3;

    [Tooltip("Lower = bigger in the rooms. Use the same number as the Gen 2 Combo Sheets so all babies match in size.")]
    public float pixelsPerUnit = 800f;

    [Tooltip("Babies are saved in Common / Rare / UltraRare folders inside this one.")]
    public string outputFolder = "Assets/Data/Aliens/Babies/Gen3";

    [Header("Fixes for drawings the artist put in the wrong spot")]
    [Tooltip("Only needed if a drawing sits in the wrong cell on the eyes-open sheet.")]
    public List<CellMove> eyesOpenMoves = new List<CellMove>();
    [Tooltip("Only needed if a drawing sits in the wrong cell on the eyes-closed sheet.")]
    public List<CellMove> eyesClosedMoves = new List<CellMove>();

    // The three features that change, in the order the guide lists them for each fixed feature
    public static TraitSlot[] ChangingSlots(TraitSlot fixedSlot)
    {
        switch (fixedSlot)
        {
            case TraitSlot.Antenna: return new[] { TraitSlot.Mouth, TraitSlot.Eyes, TraitSlot.Legs };
            case TraitSlot.Mouth: return new[] { TraitSlot.Antenna, TraitSlot.Eyes, TraitSlot.Legs };
            case TraitSlot.Eyes: return new[] { TraitSlot.Mouth, TraitSlot.Antenna, TraitSlot.Legs };
            case TraitSlot.Legs: return new[] { TraitSlot.Mouth, TraitSlot.Eyes, TraitSlot.Antenna };
            default: return null; // Body can't be the fixed feature
        }
    }

    // Which of the three changing features are swapped in each group of 7 cells: 1st, 2nd, 3rd, 1st+2nd, 1st+3rd, 2nd+3rd, all
    private static readonly int[][] Swaps =
    {
        new[] { 0 }, new[] { 1 }, new[] { 2 },
        new[] { 0, 1 }, new[] { 0, 2 }, new[] { 1, 2 },
        new[] { 0, 1, 2 },
    };

    // Where each of the baby's traits comes from for a cell (1-14) - Null for cell 0 or anything off the guide.
    public TraitOrigins TraitsForCell(int cell)
    {
        TraitSlot[] changing = ChangingSlots(fixedSlot);
        if (changing == null || cell < 1 || cell > 14) return null;

        AlienSpecies mix = cell <= 7 ? firstMix : secondMix;
        int[] swapped = Swaps[(cell - 1) % 7];

        TraitOrigins traits = new TraitOrigins
        {
            body = bodyFrom,
            antenna = bodyFrom,
            eyes = bodyFrom,
            mouth = bodyFrom,
            legs = bodyFrom,
        };
        Set(traits, fixedSlot, fixedFrom);
        foreach (int index in swapped) Set(traits, changing[index], mix);
        return traits;
    }

    private static void Set(TraitOrigins traits, TraitSlot slot, AlienSpecies from)
    {
        switch (slot)
        {
            case TraitSlot.Antenna: traits.antenna = from; break;
            case TraitSlot.Eyes: traits.eyes = from; break;
            case TraitSlot.Mouth: traits.mouth = from; break;
            case TraitSlot.Legs: traits.legs = from; break;
        }
    }
}