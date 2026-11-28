using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;

/*
 * Moves the player between the apartments and the "overlay" scenes (BreedingRoom, GameMode2) without ever unloading the apartments
 * Each overlay scene is loaded on top (additively) the first time, then just shown and hidden after that
 * Only one overlay shows at a time - opening one while another is showing swaps straight across
*/

public class SceneFlow : MonoBehaviour
{
    public enum Overlay { None, BreedingRoom, GameMode2 }

    public static SceneFlow main { get; private set; }

    [Tooltip("Name of the breeding room scene file, exactly.")]
    [SerializeField] private string breedingSceneName = "BreedingRoom";

    [Tooltip("Name of the game mode 2 scene file, exactly.")]
    [SerializeField] private string gameMode2SceneName = "GameMode2";

    [Tooltip("Apartment objects hidden while the player is in an overlay scene " +
             "(Main Camera, UI_Canvas, Directional Light, Global Volume).")]
    [SerializeField] private GameObject[] hideWhileAway;

    [Tooltip("Apartment scripts switched off while away, e.g. Furniture Editor, " +
             "so taps in the overlay scene can't select furniture.")]
    [SerializeField] private Behaviour[] pauseWhileAway;

    // Which overlay is showing right now (None = the player is in the apartments)
    public Overlay Current { get; private set; } = Overlay.None;

    public bool InBreedingRoom => Current == Overlay.BreedingRoom;
    public bool InGameMode2 => Current == Overlay.GameMode2;
    public bool IsAway => Current != Overlay.None;

    private Scene apartmentScene;
    private Scene breedingScene;
    private Scene gameMode2Scene;
    private bool busy;

    private void Awake()
    {
        if (main != null && main != this)
        {
            Debug.LogWarning("More than one SceneFlow in the scene. Destroying the extra one.", this);
            Destroy(this);
            return;
        }
        main = this;
        apartmentScene = gameObject.scene;
    }

    private void OnDestroy()
    {
        if (main == this) main = null;
    }

    public void OpenBreedingRoom() => Open(Overlay.BreedingRoom);
    public void OpenGameMode2() => Open(Overlay.GameMode2);

    private void Open(Overlay target)
    {
        if (busy || target == Overlay.None || Current == target) return;
        StartCoroutine(OpenRoutine(target));
    }

    private IEnumerator OpenRoutine(Overlay target)
    {
        busy = true;
        string sceneName = NameOf(target);
        Scene scene = SceneOf(target);

        // First visit: loads it on top of the apartments - later visits: it's already there
        if (!scene.IsValid() || !scene.isLoaded)
        {
            AsyncOperation loading = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (loading == null)
            {
                Debug.LogError($"SceneFlow: couldn't load \"{sceneName}\". " +
                               "Check the name, and that it's in File > Build Profiles > Scene List.", this);
                busy = false;
                yield break;
            }
            yield return loading;
            scene = SceneManager.GetSceneByName(sceneName);
            Remember(target, scene);
        }

        // Coming from the apartments: hide them. Coming from another overlay: hide that one instead
        if (Current == Overlay.None) SetApartmentShown(false);
        else SetSceneShown(SceneOf(Current), false);

        SetSceneShown(scene, true);
        SceneManager.SetActiveScene(scene); // Its Lighting settings (skybox) take over

        Current = target;
        busy = false;
    }

    public void ReturnToApartments()
    {
        if (Current == Overlay.None || busy) return;

        // Hidden, not unloaded, so whatever is going on in there carries on
        SetSceneShown(SceneOf(Current), false);
        SetApartmentShown(true);
        SceneManager.SetActiveScene(apartmentScene);

        Current = Overlay.None;
    }

    private string NameOf(Overlay overlay) =>
        overlay == Overlay.GameMode2 ? gameMode2SceneName : breedingSceneName;

    private Scene SceneOf(Overlay overlay) =>
        overlay == Overlay.GameMode2 ? gameMode2Scene : breedingScene;

    private void Remember(Overlay overlay, Scene scene)
    {
        if (overlay == Overlay.GameMode2) gameMode2Scene = scene;
        else breedingScene = scene;
    }

    private void SetApartmentShown(bool shown)
    {
        // Closes the furniture popup / panel before leaving
        if (!shown && FurnitureEditor.main != null) FurnitureEditor.main.Deselect();

        foreach (GameObject target in hideWhileAway)
            if (target != null) target.SetActive(shown);

        foreach (Behaviour script in pauseWhileAway)
            if (script != null) script.enabled = shown;
    }

    private static void SetSceneShown(Scene scene, bool shown)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        foreach (GameObject root in scene.GetRootGameObjects()) root.SetActive(shown);
    }
}