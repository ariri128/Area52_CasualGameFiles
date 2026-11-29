using UnityEngine;
using UnityEngine.UI;

/*
 * Goes on the spaceship (UFO) button in the HUD prefab, next to the radio - opens the GameMode2 scene
 * Works from the apartments and from the breeding room
*/

[RequireComponent(typeof(Button))]
public class OpenGameMode2Button : MonoBehaviour
{
    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Open);
    }

    private void Open()
    {
        if (SceneFlow.main != null) SceneFlow.main.OpenGameMode2();
        else Debug.LogWarning("OpenGameMode2Button: no SceneFlow found. Press Play from the Rooms scene.", this);
    }
}