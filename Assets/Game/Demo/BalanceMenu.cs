using System.Globalization;
using UnityEngine;

// F3: the balance menu. A tab for the player, the synth, its effects and one per enemy, a slider and a number box for
// every value in BalanceTuning's table (IMGUI, Faceplate kit). The game keeps running, so a
// change is felt at once: it applies to the player and to enemies already alive, and to every
// enemy that spawns later. Changes are saved as they are made and come back the next time the
// game runs. Creates itself in every scene, so no scene builder has to add it.
public class BalanceMenu : MonoBehaviour
{
    [SerializeField] KeyCode key = KeyCode.F3;

    const float Width = 480f, RowHeight = 24f, GroupHeight = 26f, Pad = 14f;
    const int TabsPerRow = 4;

    GUIStyle title, tabStyle, tabOn, group, label, changed, readout, field, button, hint, small;
    int tab;
    Vector2 scroll;
    string editId, editText;
    string tip = "";
    float copiedAt = -10f;
    SynthPlayerInput blocking;

    public bool Open { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create() {
        if (FindObjectOfType<BalanceMenu>() != null)
            return;
        var go = new GameObject("BalanceMenu");
        DontDestroyOnLoad(go);
        go.AddComponent<BalanceMenu>();
    }

    void Update() {
        if (Input.GetKeyDown(key))
            SetOpen(!Open);
    }

    public void SetOpen(bool open) {
        if (open == Open)
            return;
        Open = open;
        if (open)
            LearnDefaults();
        else {
            Block(false);
            editId = null;
            BalanceTuning.Flush();
        }
    }

    void OnDisable() {
        Block(false);
        BalanceTuning.Flush();
    }

    // Enemy defaults come from the prefabs, so their tabs can be edited before one has spawned
    static void LearnDefaults() {
        if (PlayerController.Instance != null)
            BalanceTuning.LearnDefaults(PlayerController.Instance);
        foreach (var enemy in Enemy.Active)
            BalanceTuning.LearnDefaults(enemy);
        foreach (var weapon in FindObjectsOfType<EnvelopeWeapon>())
            BalanceTuning.LearnDefaults(weapon.Tuning);
        CityKit kit = CityKit.Default;
        if (kit == null || kit.enemyPrefabs == null)
            return;
        foreach (var prefab in kit.enemyPrefabs) {
            Enemy enemy = prefab != null ? prefab.GetComponent<Enemy>() : null;
            if (enemy != null)
                BalanceTuning.LearnDefaults(enemy);
        }
    }

    // The weapon doesn't fire while the mouse is on the panel
    void Block(bool on) {
        SynthPlayerInput input = on && PlayerController.Instance != null ? PlayerController.Instance.GetComponent<SynthPlayerInput>() : null;
        if (input == blocking)
            return;
        if (blocking != null)
            blocking.SetBlocked(this, false);
        blocking = input;
        if (blocking != null)
            blocking.SetBlocked(this, true);
    }

    void OnGUI() {
        if (!Open)
            return;
        EnsureStyles();
        GUI.depth = -8;
        float scale = Faceplate.GuiScale();
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale, height = Screen.height / scale;

        var plate = new Rect(width - Width - 12f, 12f, Width, Mathf.Min(height - 24f, 760f));
        if (Event.current.type == EventType.Repaint)
            Block(plate.Contains(Event.current.mousePosition));
        Faceplate.Panel(plate);
        Faceplate.Engraved(new Rect(plate.x + Pad, plate.y + 8f, 200f, 26f), "BALANCE", title);
        GUI.Label(new Rect(plate.xMax - 210f - Pad, plate.y + 8f, 210f, 26f), key + " closes  ·  saved as you go", hint);

        // Tabs, with the number of changed values on each
        var owners = BalanceTuning.Owners;
        int tabRows = (owners.Count + TabsPerRow - 1) / TabsPerRow;
        float tabWidth = (plate.width - Pad * 2f) / TabsPerRow;
        for (int i = 0; i < owners.Count; i++) {
            int count = BalanceTuning.ChangedCount(owners[i]);
            var rect = new Rect(plate.x + Pad + i % TabsPerRow * tabWidth, plate.y + 40f + i / TabsPerRow * 29f, tabWidth - 3f, 26f);
            if (GUI.Button(rect, owners[i].title + (count > 0 ? " ·" + count : ""), i == tab ? tabOn : tabStyle)) {
                tab = i;
                scroll = Vector2.zero;
                editId = null;
                GUI.FocusControl(null);
            }
        }
        BalanceOwner owner = owners[Mathf.Clamp(tab, 0, owners.Count - 1)];

        // Rows
        float top = 45f + tabRows * 29f;
        var view = new Rect(plate.x + Pad, plate.y + top, plate.width - Pad * 2f, plate.height - top - 78f);
        float contentHeight = 0f;
        string lastGroup = null;
        foreach (var f in owner.fields) {
            if (f.group != lastGroup)
                contentHeight += GroupHeight;
            lastGroup = f.group;
            contentHeight += RowHeight;
        }
        Faceplate.Lcd(view);
        view = Faceplate.Inset(view, 4f);
        var content = new Rect(0f, 0f, view.width - 18f, contentHeight);
        string hovered = "";
        scroll = GUI.BeginScrollView(view, scroll, content);
        float y = 0f;
        lastGroup = null;
        foreach (var f in owner.fields) {
            if (f.group != lastGroup) {
                GUI.Label(new Rect(4f, y + 4f, content.width, GroupHeight - 4f), f.group.ToUpperInvariant(), group);
                HudDraw.Fill(new Rect(4f, y + GroupHeight - 2f, content.width - 8f, 1f), Faceplate.Br2);
                y += GroupHeight;
                lastGroup = f.group;
            }
            var row = new Rect(0f, y, content.width, RowHeight);
            if (row.Contains(Event.current.mousePosition))
                hovered = f.tip;
            Row(row, f);
            y += RowHeight;
        }
        GUI.EndScrollView();
        if (Event.current.type == EventType.Repaint)
            tip = hovered;
        if (editId != null && GUI.GetNameOfFocusedControl() != editId)
            editId = null;

        // Footer: the hovered row's note, then the buttons
        GUI.Label(new Rect(plate.x + Pad, plate.yMax - 72f, plate.width - Pad * 2f, 20f), tip, small);
        float by = plate.yMax - 46f, bw = (plate.width - Pad * 2f - 12f) / 3f;
        if (GUI.Button(new Rect(plate.x + Pad, by, bw, 28f), "RESET " + owner.title.ToUpperInvariant(), button))
            BalanceTuning.Reset(owner);
        if (GUI.Button(new Rect(plate.x + Pad + bw + 6f, by, bw, 28f), "RESET ALL", button))
            BalanceTuning.ResetAll();
        bool copied = Time.unscaledTime - copiedAt < 1.5f;
        if (GUI.Button(new Rect(plate.x + Pad + (bw + 6f) * 2f, by, bw, 28f), copied ? "COPIED" : "COPY CHANGES", button)) {
            GUIUtility.systemCopyBuffer = BalanceTuning.Export();
            copiedAt = Time.unscaledTime;
        }
        GUI.Label(new Rect(plate.x + Pad, plate.yMax - 17f, plate.width - Pad * 2f, 14f), "highlighted = changed  ·  click the default to restore it  ·  max HP applies as a fraction", hint);
    }

    // label | slider | number box | default (click to restore)
    void Row(Rect row, BalanceField f) {
        bool isChanged = BalanceTuning.IsChanged(f);
        GUI.Label(new Rect(row.x + 6f, row.y, 168f, row.height), f.label, isChanged ? changed : label);
        if (!f.hasDefault && !isChanged) {
            GUI.Label(new Rect(row.x + 178f, row.y, row.width - 178f, row.height), "not seen yet: spawn one", readout);
            return;
        }

        float value = BalanceTuning.Value(f);
        var sliderRect = new Rect(row.x + 178f, row.y + 6f, row.width - 178f - 126f, row.height - 8f);
        float slid = GUI.HorizontalSlider(sliderRect, Mathf.Clamp(value, f.min, f.max), f.min, f.max);
        if (!Mathf.Approximately(slid, Mathf.Clamp(value, f.min, f.max))) {
            // Sliders land on tidy numbers; type a value for anything finer
            float step = f.whole ? 1f : Step(f.max - f.min);
            BalanceTuning.Set(f, Mathf.Round(slid / step) * step);
            editId = null;
            value = BalanceTuning.Value(f);
        }

        var box = new Rect(sliderRect.xMax + 6f, row.y + 2f, 56f, row.height - 4f);
        string shown = editId == f.Id ? editText : BalanceTuning.Format(value);
        GUI.SetNextControlName(f.Id);
        string typed = GUI.TextField(box, shown, 8, field);
        if (typed != shown) {
            editId = f.Id;
            editText = typed;
            if (float.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) && parsed >= 0f)
                BalanceTuning.Set(f, parsed);
        }

        var defaultRect = new Rect(box.xMax + 4f, row.y + 2f, 58f, row.height - 4f);
        if (f.hasDefault && isChanged) {
            if (GUI.Button(defaultRect, BalanceTuning.Format(f.defaultValue), small)) {
                BalanceTuning.Reset(f);
                editId = null;
                GUI.FocusControl(null);
            }
        }
    }

    // 0.01, 0.05, 0.1, 0.5 ... so about a hundred stops fit the range
    static float Step(float range) {
        float raw = range / 100f;
        float power = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(Mathf.Max(raw, 1e-4f))));
        float lead = raw / power;
        return (lead < 1.5f ? 1f : lead < 3.5f ? 2.5f : lead < 7.5f ? 5f : 10f) * power;
    }

    void EnsureStyles() {
        if (title != null)
            return;
        title = Faceplate.Label(20, Faceplate.Br6);
        tabStyle = Faceplate.Button(12);
        tabOn = Faceplate.Button(12, lit: true);
        group = Faceplate.Label(12, Faceplate.Br5);
        label = Faceplate.Label(13, Faceplate.Pa2);
        changed = Faceplate.Label(13, Faceplate.Pe2);
        readout = Faceplate.Readout(12, Faceplate.Co4);
        field = new GUIStyle(GUI.skin.textField) { font = Faceplate.ReadoutFont, fontSize = 13, alignment = TextAnchor.MiddleRight };
        button = Faceplate.Button(12);
        hint = Faceplate.Label(10, Faceplate.Tw6, TextAnchor.MiddleRight);
        small = Faceplate.Readout(12, Faceplate.Le3);
    }
}
