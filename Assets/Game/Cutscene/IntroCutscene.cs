using System;
using System.Collections.Generic;
using UnityEngine;

// The intro cutscene: the city's past in thirteen textless stills (CutsceneStills), shown full
// screen before the tutorial begins. A still that changes in place re-fades quickly (the same
// picture, something moved); a new scene cross-fades slowly; the last one fades out onto the game.
// It runs on unscaled time over whatever is underneath, blocks the player and the weapon while it
// plays, and is skipped by holding Space. Headless runs don't play it unless told to.
public class IntroCutscene : MonoBehaviour
{
    [SerializeField] float stateSeconds = 1.9f, stillSeconds = 3.2f;
    [SerializeField] float stateFade = 0.28f, stillFade = 1.3f, endFade = 1.6f;
    [SerializeField] float skipHold = 0.7f;

    // Tests: play even in batch mode, and how fast
    public static bool ForceInBatch { get; set; }
    public static float Speed { get; set; } = 1f;
    public static bool ShouldPlay => !Application.isBatchMode || ForceInBatch;
    public static IntroCutscene Current { get; private set; }

    readonly List<Texture2D[]> textures = new List<Texture2D[]>();
    CutsceneStills.Still[] stills;
    PlayerController player;
    SynthPlayerInput input;
    Action done;
    int still, state;
    Texture2D from, to;
    float fade = 1f, fadeTime = 1f, hold, held, ending = -1f;
    GUIStyle hint;

    public int StillIndex => still;
    public int StateIndex => state;
    public int StillCount => stills != null ? stills.Length : 0;
    public bool Ending => ending >= 0f;

    public static IntroCutscene Play(PlayerController player, Action done = null) {
        if (Current != null) Current.Finish();
        var go = new GameObject("Intro Cutscene");
        var cut = go.AddComponent<IntroCutscene>();
        cut.player = player;
        cut.done = done;
        Current = cut;
        return cut;
    }

    void Awake() {
        stills = CutsceneStills.All();
        foreach (CutsceneStills.Still s in stills) {
            var list = new Texture2D[s.states.Length];
            for (int i = 0; i < list.Length; i++) {
                var canvas = new CutsceneCanvas();
                s.states[i](canvas);
                list[i] = canvas.ToTexture();
            }
            textures.Add(list);
        }
        to = textures[0][0];
    }

    void Start() {
        if (player != null) {
            player.InputBlocked = true;
            input = player.GetComponent<SynthPlayerInput>();
            if (input != null) input.SetBlocked(this, true);
        }
    }

    void OnDestroy() {
        foreach (Texture2D[] list in textures) {
            foreach (Texture2D t in list) if (t != null) Destroy(t);
        }
        if (Current == this) Current = null;
    }

    void Update() {
        float dt = Time.unscaledDeltaTime * Mathf.Max(0.01f, Speed);
        if (ending >= 0f) {
            ending += dt;
            if (ending >= endFade) Finish();
            return;
        }
        held = Input.GetKey(KeyCode.Space) ? held + Time.unscaledDeltaTime : 0f;
        if (held >= skipHold) {
            Skip();
            return;
        }
        fade = Mathf.Min(1f, fade + dt / Mathf.Max(0.01f, fadeTime));
        hold += dt;
        bool more = state + 1 < stills[still].states.Length;
        if (hold < (more ? stateSeconds : stillSeconds))
            return;
        hold = 0f;
        if (more) Show(still, state + 1, stateFade);
        else if (still + 1 < stills.Length) Show(still + 1, 0, stillFade);
        else ending = 0f;
    }

    void Show(int nextStill, int nextState, float seconds) {
        from = to;
        still = nextStill;
        state = nextState;
        to = textures[still][state];
        fade = 0f;
        fadeTime = seconds;
    }

    // Straight to the fade onto the game
    public void Skip() {
        if (ending < 0f) ending = 0f;
    }

    void Finish() {
        if (player != null) player.InputBlocked = false;
        if (input != null) input.SetBlocked(this, false);
        Action then = done;
        done = null;
        if (Current == this) Current = null;
        Destroy(gameObject);
        then?.Invoke();
    }

    void OnGUI() {
        GUI.depth = -100;
        float alpha = ending >= 0f ? 1f - Mathf.Clamp01(ending / endFade) : 1f;
        var screen = new Rect(0, 0, Screen.width, Screen.height);
        GUI.color = new Color(0f, 0f, 0f, alpha);
        GUI.DrawTexture(screen, Texture2D.whiteTexture);
        // 16:9, as large as fits
        float w = Mathf.Min(Screen.width, Screen.height * 16f / 9f), h = w * 9f / 16f;
        var frame = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        if (from != null && fade < 1f) {
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(frame, from);
        }
        GUI.color = new Color(1f, 1f, 1f, alpha * (from != null ? fade : 1f));
        GUI.DrawTexture(frame, to);
        if (ending < 0f) {
            hint ??= Faceplate.Label(12, Faceplate.Tw6, TextAnchor.LowerRight);
            GUI.color = new Color(1f, 1f, 1f, held > 0f ? 0.9f : 0.35f);
            GUI.Label(new Rect(0, 0, Screen.width - 16f, Screen.height - 12f), held > 0f ? "skipping..." : "hold SPACE to skip", hint);
        }
        GUI.color = Color.white;
    }
}
