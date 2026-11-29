using UnityEngine;
using System.Collections.Generic;
using TMPro;
using UnityEngine.UI;

/*
 * Game mode 2's Alien Selection panel: one alien box with arrows (same AlienPickerBox as the breeding room),
 * plus a Play button and a Return button
 * The Play button's text and what Return does depend on where the panel was opened from:
 *   Start Game panel -> "Play",       Return goes back to Start Game
 *   Pause panel      -> "Resume",     Return goes back to Pause
 *   Game End panel   -> "Play Again", Return goes back to Game End
 * Opens on "nothing selected", and Play stays greyed out until an alien is showing
 * Only aliens that are home can be picked (not ones away breeding or exploring)
*/

public class GameMode2AlienSelection : MonoBehaviour
{
    public enum Mode { FromStart, FromPause, FromEnd }

    [Header("Parts")]
    [SerializeField] private GameMode2Menu menu;
    [SerializeField] private AlienPickerBox pickerBox;
    [SerializeField] private Button playButton;
    [Tooltip("The text on the Play button.")]
    [SerializeField] private TMP_Text playButtonLabel;
    [SerializeField] private Button returnButton;

    [Header("Nothing selected")]
    [Tooltip("Picture the box shows before an alien is picked (icon_nothing_selected, same as the breeding room).")]
    [SerializeField] private Sprite nothingSelectedSprite;
    [Tooltip("Name shown under it. Can be left empty.")]
    [SerializeField] private string nothingSelectedLabel = "";

    [Header("Play button text")]
    [SerializeField] private string playText = "Play";
    [SerializeField] private string resumeText = "Resume";
    [SerializeField] private string playAgainText = "Play Again";

    public Mode CurrentMode { get; private set; }
    public OwnedAlien Pick { get; private set; }

    private void Awake()
    {
        pickerBox.onArrowPressed.AddListener(Scroll);
        playButton.onClick.AddListener(OnPlayPressed);
        returnButton.onClick.AddListener(OnReturnPressed);
    }

    private void OnEnable()
    {
        if (AlienRoster.main != null) AlienRoster.main.onChanged.AddListener(Refresh);
        Refresh();
    }

    private void OnDisable()
    {
        if (AlienRoster.main != null) AlienRoster.main.onChanged.RemoveListener(Refresh);
    }

    // Called by GameMode2Menu just before the panel is shown
    public void Open(Mode mode)
    {
        CurrentMode = mode;
        Pick = null; // Always starts on "nothing selected"

        if (playButtonLabel != null)
        {
            playButtonLabel.text = mode == Mode.FromPause ? resumeText
                                 : mode == Mode.FromEnd ? playAgainText
                                 : playText;
        }
        Refresh();
    }

    // "Nothing selected" (null) first, then every alien that's home
    private List<OwnedAlien> Choices()
    {
        List<OwnedAlien> choices = new List<OwnedAlien> { null };
        if (AlienRoster.main != null) choices.AddRange(AlienRoster.main.AvailableForBreeding());
        return choices;
    }

    private void Scroll(int step)
    {
        List<OwnedAlien> choices = Choices();
        int index = Mathf.Max(0, choices.IndexOf(Pick));
        index = (index + step + choices.Count) % choices.Count; // Wraps around both ways
        Pick = choices[index];
        Refresh();
    }

    private void Refresh()
    {
        if (AlienRoster.main == null)
        {
            Debug.LogWarning("GameMode2AlienSelection: no AlienRoster. Press Play from the Rooms scene.", this);
            return;
        }

        // A pick that's no longer home (sold, sent exploring) goes back to nothing selected
        if (Pick != null && !AlienRoster.main.AvailableForBreeding().Contains(Pick)) Pick = null;

        if (Pick != null && Pick.species != null)
            pickerBox.Show(Pick.species.sprite, Pick.DisplayName);
        else
            pickerBox.Show(nothingSelectedSprite, nothingSelectedLabel);

        playButton.interactable = Pick != null;
    }

    private void OnPlayPressed()
    {
        if (Pick == null) return;
        menu.OnAlienChosen(Pick, CurrentMode);
    }

    private void OnReturnPressed()
    {
        menu.OnSelectionReturn(CurrentMode);
    }
}