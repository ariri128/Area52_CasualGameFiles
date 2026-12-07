using UnityEngine;
using UnityEngine.UI;

/*
 * Goes on the settings (gear) button in the HUD prefab - opens the Settings popup
*/

[RequireComponent(typeof(Button))]
public class OpenSettingsButton : MonoBehaviour
{
    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Open);
    }

    private void Open()
    {
        if (SettingsPopup.main != null) SettingsPopup.main.Open();
        else Debug.LogWarning("OpenSettingsButton: no SettingsPopup in the Rooms scene.", this);
    }
}