using UnityEngine;

// Dev mode: the dev panel's key (F1) also unlocks what players don't see, for the rest of the
// session (never saved): the city run's generation settings and the lookbook rooms on the title
// screen, and time, weather and the run's seed in the pause menu. Nothing on screen says it's on.
public static class DevMode
{
    public const KeyCode Key = KeyCode.F1;

    public static bool On { get; private set; }

    public static void Unlock() => On = true;

    // Tests switch it back off
    public static void Reset() => On = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install() {
        var go = new GameObject("DevMode") { hideFlags = HideFlags.HideAndDontSave };
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Watcher>();
    }

    // Watches for the key in every scene
    class Watcher : MonoBehaviour
    {
        void Update() {
            if (!On && Input.GetKeyDown(Key))
                Unlock();
        }
    }
}
