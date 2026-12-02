using System;
using UnityEngine;
using UnityEngine.Rendering;

// Time of day and weather, the player-facing controls for both (pause menu, launch settings, T / Y
// keys) and what they do on screen: the composed look (CityKit.ComposeLook: Soft Stone palette with
// the time's light and the weather's fog), settled snow and wet ground on the city shaders, and the
// falling rain, snow and blown dust drawn over the pixel view. The generated city uses its area's
// time and weather unless one is picked; the lookbook rooms keep their own look until one is.
public class Atmosphere : MonoBehaviour
{
    public const string SoftStone = "Soft Stone";

    [SerializeField] KeyCode timeKey = KeyCode.T;
    [SerializeField] KeyCode weatherKey = KeyCode.Y;
    [SerializeField] bool keys = true;

    public static Atmosphere Instance { get; private set; }
    public static event Action Changed;

    // "" = the area's / room's own
    public string Time { get; private set; } = "";
    public string Weather { get; private set; } = "";
    public bool Overridden => Time.Length > 0 || Weather.Length > 0;

    // What is showing now (resolved against the area defaults)
    public string ShownTime { get; private set; } = "";
    public string ShownWeather { get; private set; } = "";

    ParticleSystem rain, snow, dust;
    Transform particlesRoot;
    float shownSnow;

    void OnEnable() {
        Instance = this;
    }

    void OnDisable() {
        if (Instance == this)
            Instance = null;
        Shader.SetGlobalVector("_CityWeather", Vector4.zero);
    }

    public static string[] TimeNames {
        get {
            CityKit kit = CityKit.Default;
            if (kit == null || kit.times.Count == 0) return new[] { "morning", "overcast", "dusk", "night" };
            return kit.times.ConvertAll(t => t.name).ToArray();
        }
    }

    public static string[] WeatherNames {
        get {
            CityKit kit = CityKit.Default;
            if (kit == null || kit.weathers.Count == 0) return new[] { "clear", "mist", "rain", "wind", "snow" };
            return kit.weathers.ConvertAll(w => w.name).ToArray();
        }
    }

    public static string Label(string name) {
        CityKit kit = CityKit.Default;
        if (kit != null) {
            CityKit.TimeOfDay t = kit.TimeNamed(name);
            if (t != null && !string.IsNullOrEmpty(t.label)) return t.label;
            CityKit.Weather w = kit.WeatherNamed(name);
            if (w != null && !string.IsNullOrEmpty(w.label)) return w.label;
        }
        return string.IsNullOrEmpty(name) ? "Area default" : char.ToUpper(name[0]) + name.Substring(1);
    }

    // Picks a time and weather ("" = the area's own); the city relights at once
    public void Set(string time, string weather) {
        Time = time ?? "";
        Weather = weather ?? "";
        Changed?.Invoke();
        if (StretchWorld.Active == null && VoxelRoom.Active != null)
            VoxelRoom.Active.Activate();
    }

    public void CycleTime() {
        string[] names = TimeNames;
        int i = Array.IndexOf(names, ShownTime);
        Set(names[(i + 1 + names.Length) % names.Length], Weather.Length > 0 ? Weather : ShownWeather);
    }

    public void CycleWeather() {
        string[] names = WeatherNames;
        int i = Array.IndexOf(names, ShownWeather);
        Set(Time.Length > 0 ? Time : ShownTime, names[(i + 1 + names.Length) % names.Length]);
    }

    void Update() {
        if (keys && !PauseMenuOpen) {
            if (Input.GetKeyDown(timeKey)) CycleTime();
            if (Input.GetKeyDown(weatherKey)) CycleWeather();
        }
        Camera cam = Camera.main;
        if (cam != null)
            FollowCamera(cam);
    }

    static bool PauseMenuOpen => PauseMenu.Current != null && PauseMenu.Current.Open;

    // ---------------------------------------------------------------- looks

    // The look to show for an area default time + weather (picked ones win)
    public TierLook Compose(CityKit kit, string palette, string areaTime, string areaWeather) {
        ShownTime = Time.Length > 0 ? Time : areaTime;
        ShownWeather = Weather.Length > 0 ? Weather : areaWeather;
        TierLook look = kit.ComposeLook(palette, ShownTime, ShownWeather);
        ApplyWeather(kit.WeatherNamed(ShownWeather));
        return look;
    }

    // A lookbook room's own look, or a composed one in its palette once a time or weather is picked
    public static TierLook Adjust(CityKit kit, TierLook own) {
        Atmosphere a = Instance;
        if (a == null || !a.Overridden || kit == null || kit.times.Count == 0) {
            if (a != null) {
                a.ShownTime = "";
                a.ShownWeather = "";
                a.ApplyWeather(null);
            }
            return own;
        }
        TierLook look = a.Compose(kit, own.palette, "dusk", "clear");
        look.floodHeight = own.floodHeight;
        return look;
    }

    void ApplyWeather(CityKit.Weather w) {
        float snowAmount = w != null ? w.snow : 0f;
        shownSnow = snowAmount;
        Shader.SetGlobalVector("_CityWeather", new Vector4(snowAmount, w != null && w.wet ? 1f : 0f, 0f, 0f));
        EnsureParticles();
        string n = w != null ? w.name : "";
        SetEmitting(rain, n == "rain");
        SetEmitting(snow, snowAmount > 0.01f);
        SetEmitting(dust, n == "wind");
    }

    // ---------------------------------------------------------------- particles (full resolution overlay)

    static void SetEmitting(ParticleSystem ps, bool on) {
        if (ps == null) return;
        if (on && !ps.isPlaying) ps.Play();
        else if (!on && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void FollowCamera(Camera cam) {
        if (particlesRoot == null)
            return;
        particlesRoot.SetPositionAndRotation(cam.transform.position + cam.transform.forward * 20f, cam.transform.rotation);
        float h = cam.orthographic ? cam.orthographicSize : 8f, w = h * cam.aspect;
        foreach (ParticleSystem ps in new[] { rain, snow, dust }) {
            if (ps == null) continue;
            var shape = ps.shape;
            shape.scale = new Vector3(w * 2.4f, ps == dust ? h * 2.2f : 0.5f, 1f);
            shape.position = ps == dust ? Vector3.zero : new Vector3(0f, h * 1.15f, 0f);
        }
    }

    void EnsureParticles() {
        if (particlesRoot != null)
            return;
        particlesRoot = new GameObject("Weather").transform;
        particlesRoot.SetParent(transform, false);
        rain = Particles("Rain", new Color(0.78f, 0.82f, 0.95f, 0.55f), 260f, new Vector2(0.9f, 1.1f), 26f, 0.035f, true);
        snow = Particles("Snow", new Color(0.95f, 0.95f, 1f, 0.9f), 120f, new Vector2(4f, 7f), 2.2f, 0.07f, false);
        dust = Particles("Dust", new Color(0.86f, 0.74f, 0.58f, 0.45f), 70f, new Vector2(1.2f, 2.2f), 0f, 0.05f, false);
        var dv = dust.velocityOverLifetime;
        dv.enabled = true;
        dv.space = ParticleSystemSimulationSpace.Local;
        dv.x = new ParticleSystem.MinMaxCurve(9f, 14f);
        dv.y = new ParticleSystem.MinMaxCurve(-1f, 1f);
        dv.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var sn = snow.noise;
        sn.enabled = true;
        sn.strength = 0.6f;
        sn.frequency = 0.4f;
    }

    ParticleSystem Particles(string name, Color color, float rate, Vector2 life, float fall, float size, bool streak) {
        var go = new GameObject(name);
        go.layer = PixelView.OverlayLayer;
        go.transform.SetParent(particlesRoot, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.3f);
        main.startColor = color;
        main.maxParticles = Mathf.CeilToInt(rate * life.y) + 20;
        // weather is always around the camera: never paused by visibility culling
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = ps.emission;
        emission.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(streak ? -2.5f : -0.4f, streak ? -1.5f : 0.4f);
        velocity.y = new ParticleSystem.MinMaxCurve(-fall * 1.1f, -fall * 0.9f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = RuntimeArt.SpriteMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.renderMode = streak ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        if (streak) {
            renderer.velocityScale = 0.022f;
            renderer.lengthScale = 1f;
        }
        renderer.sortingOrder = 60;
        return ps;
    }
}
