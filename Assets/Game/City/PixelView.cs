using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Renders the world on one coarse pixel grid: the camera this sits on draws into a small
// point-sampled target (270 px tall by default, 22.6 px per metre), which a second camera
// upscales to the screen. The world camera is snapped to that grid and the leftover fraction
// of a pixel is applied in the upscale, so scrolling is smooth but texels never shimmer. With
// whole-pixel scaling (the default) every pixel of the grid covers the same whole number of screen
// pixels: the grid's height follows the screen (about 270, exactly 270 at 1080 and 2160 lines)
// and the leftover scroll moves in whole screen pixels, so dithered surfaces don't crawl.
// Anything on OverlayLayer (note traces, damage numbers, glows) is drawn at full screen
// resolution on top; IMGUI HUDs are untouched. Actor models get their one-pixel outline here
// (ActorOutline), since only this camera knows the pixel grid. In play mode it also sets the
// depth lean (DepthLean) from the player's setting, centred on the camera's smooth position.
[ExecuteAlways]
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Camera))]
public class PixelView : MonoBehaviour
{
    // Built-in layers, so no project settings are involved
    public const int OverlayLayer = 1;  // "TransparentFX": full-resolution effects
    public const int PresentLayer = 5;  // "UI": the upscale quad
    // 16 px per metre along a ground axis at 45 degrees of yaw, as in the lookbook
    public const float PixelsPerMetre = 22.627417f;

    [Tooltip("Height of the pixel grid in the wide view (480x270 at 16:9)")]
    [SerializeField] int wideHeight = 270;
    [Tooltip("Height of the pixel grid in the close view (320x180 at 16:9)")]
    [SerializeField] int zoomHeight = 180;
    [SerializeField] bool zoomed;
    [SerializeField] KeyCode zoomKey = KeyCode.Z;
    [Tooltip("Scale the grid by a whole number of screen pixels (its height then follows the screen). Off: always exactly the height above, blended at the edges, which makes dithered floors shimmer while the camera moves")]
    [SerializeField] bool wholePixels = true;
    [SerializeField] bool bloom = true;
    [Header("Depth lean (pause menu: Off / Subtle / Strong)")]
    [Tooltip("Sideways metres per metre of height per metre from the screen's centre (Subtle): a 15 m facade at the edge of the wide view leans ~6 px")]
    [SerializeField] float subtleLean = 0.0017f;
    [Tooltip("The same for Strong")]
    [SerializeField] float strongLean = 0.0042f;

    // How far below the floor scenery may sit and still be pulled into view by the lean (culling margin)
    const float LeanReachBelow = 40f;

    static PixelView current;
    // The pixel view in use (what a backdrop places itself behind)
    public static PixelView Current => current;

    Camera world;
    Camera present;
    Camera overlay;
    Transform quad;
    Transform sky;
    Material presentMaterial;
    Material skyMaterial;
    Texture2D skyTexture;
    RenderTexture target;
    GameObject volumeObject;
    VolumeProfile profile;
    FollowCamera follow;
    ActorOutline outline;
    Vector2 remainder;
    // Part of the target shown on screen: its size and its bottom-left corner (target pixels)
    Vector2 window, origin;
    // A capture's size in place of the screen's
    Vector2Int outputOverride;

    public int PixelHeight => zoomed ? zoomHeight : wideHeight;
    public int PixelWidth => Mathf.Max(2, Mathf.RoundToInt(PixelHeight * Aspect * 0.5f) * 2);
    public bool Zoomed {
        get => zoomed;
        set => zoomed = value;
    }
    public Camera WorldCamera => world;
    // While the editor starts up or enters play mode the screen can briefly report a height of 0 or
    // 1, which would ask for a target hundreds of thousands of pixels wide: assume 16:9 until it settles
    float Aspect => outputOverride.y > 0 ? (float)outputOverride.x / outputOverride.y
        : Screen.width < 16 || Screen.height < 16 ? 16f / 9f
        : Mathf.Clamp((float)Screen.width / Screen.height, 0.25f, 4f);
    // Screen pixels per grid pixel (0 = not a whole number: the grid is always PixelHeight tall)
    int Scale {
        get {
            if (!wholePixels) return 0;
            if (outputOverride.y > 0) return Mathf.Max(1, Mathf.RoundToInt((float)outputOverride.y / PixelHeight));
            return Screen.width < 16 || Screen.height < 16 ? 0 : Mathf.Max(1, Mathf.RoundToInt((float)Screen.height / PixelHeight));
        }
    }

    // Without a graphics device (headless test runs) there is nothing to draw into, and Unity's
    // null device crashes drawing lines into an offscreen target: the camera is left as it is
    static bool Headless => SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;

    public static PixelView For(Camera camera) =>
        current != null && current.world == camera && current.present != null && current.isActiveAndEnabled ? current : null;

    void OnEnable() {
        current = this;
        world = GetComponent<Camera>();
        follow = GetComponent<FollowCamera>();
        world.orthographic = true;
        if (Headless)
            return;
        world.cullingMask = ~((1 << OverlayLayer) | (1 << PresentLayer));
        Build();
        Refresh();
        outline = new ActorOutline();
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    }

    void OnBeginCamera(ScriptableRenderContext context, Camera camera) {
        if (outline != null)
            outline.Enqueue(camera, camera == world && present != null);
    }

    void OnDisable() {
        if (current == this) {
            current = null;
            DepthLean.Off();
        }
        if (world != null)
            world.ResetCullingMatrix();
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        if (outline != null)
            outline.Dispose();
        outline = null;
        if (world != null)
            world.targetTexture = null;
        Kill(present != null ? present.gameObject : null);
        Kill(overlay != null ? overlay.gameObject : null);
        Kill(volumeObject);
        Kill(presentMaterial);
        Kill(sky != null ? sky.gameObject : null);
        Kill(skyMaterial);
        Kill(skyTexture);
        Kill(profile);
        if (target != null) {
            target.Release();
            Kill(target);
        }
        target = null;
    }

    static void Kill(Object o) {
        if (o == null)
            return;
        if (Application.isPlaying)
            Destroy(o);
        else
            DestroyImmediate(o);
    }

    void Build() {
        var presentGo = new GameObject("Pixel Present Camera") { hideFlags = HideFlags.HideAndDontSave };
        presentGo.transform.position = new Vector3(0f, 0f, -5000f);
        present = presentGo.AddComponent<Camera>();
        present.orthographic = true;
        present.orthographicSize = 0.5f;
        present.nearClipPlane = 0.1f;
        present.farClipPlane = 5f;
        present.clearFlags = CameraClearFlags.SolidColor;
        present.backgroundColor = Color.black;
        present.cullingMask = 1 << PresentLayer;
        present.depth = world.depth + 10f;
        present.allowHDR = false;

        var shader = Resources.Load<Shader>("SynthGame/PixelPresent");
        presentMaterial = new Material(shader != null ? shader : Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
        var quadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quadGo.hideFlags = HideFlags.HideAndDontSave;
        Kill(quadGo.GetComponent<Collider>());
        quadGo.layer = PresentLayer;
        quad = quadGo.transform;
        quad.SetParent(presentGo.transform, false);
        quad.localPosition = new Vector3(0f, 0f, 1f);
        var quadRenderer = quadGo.GetComponent<MeshRenderer>();
        quadRenderer.sharedMaterial = presentMaterial;
        quadRenderer.shadowCastingMode = ShadowCastingMode.Off;

        // Sky gradient at the back of the world camera's view; hidden until a room sets one
        var skyGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        skyGo.name = "Pixel Sky";
        skyGo.hideFlags = HideFlags.HideAndDontSave;
        Kill(skyGo.GetComponent<Collider>());
        sky = skyGo.transform;
        sky.SetParent(transform, false);
        var skyShader = Resources.Load<Shader>("SynthGame/CitySky");
        skyMaterial = new Material(skyShader != null ? skyShader : Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
        var skyRenderer = skyGo.GetComponent<MeshRenderer>();
        skyRenderer.sharedMaterial = skyMaterial;
        skyRenderer.shadowCastingMode = ShadowCastingMode.Off;
        skyGo.SetActive(false);

        var overlayGo = new GameObject("Pixel Overlay Camera") { hideFlags = HideFlags.HideAndDontSave };
        overlayGo.transform.SetParent(transform, false);
        overlay = overlayGo.AddComponent<Camera>();
        overlay.orthographic = true;
        overlay.nearClipPlane = world.nearClipPlane;
        overlay.farClipPlane = world.farClipPlane;
        overlay.cullingMask = 1 << OverlayLayer;
        overlay.allowHDR = false;

        var overlayData = overlay.GetUniversalAdditionalCameraData();
        overlayData.renderType = CameraRenderType.Overlay;
        overlayData.renderShadows = false;
        var presentData = present.GetUniversalAdditionalCameraData();
        presentData.renderShadows = false;
        presentData.cameraStack.Add(overlay);
        presentData.renderPostProcessing = bloom;
        world.GetUniversalAdditionalCameraData().renderPostProcessing = false;

        if (bloom) {
            // A light glow on the brightest (emissive) texels and a vignette, at screen resolution
            volumeObject = new GameObject("Pixel Post Volume") { hideFlags = HideFlags.HideAndDontSave };
            var volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.HideAndDontSave;
            var glow = profile.Add<Bloom>();
            glow.threshold.Override(0.74f);
            glow.intensity.Override(0.55f);
            glow.scatter.Override(0.62f);
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(0.28f);
            vignette.smoothness.Override(0.5f);
            vignette.color.Override(new Color(0.05f, 0.03f, 0.07f));
            volume.sharedProfile = profile;
        }
    }

    void Update() {
        if (Application.isPlaying && zoomKey != KeyCode.None && Input.GetKeyDown(zoomKey) && GUIUtility.keyboardControl == 0)
            zoomed = !zoomed;
    }

    void LateUpdate() => Refresh();

    // Sizes the target for the current screen, snaps the camera and lines the cameras up
    void Refresh() {
        if (world == null || present == null)
            return;
        int scale = Scale;
        if (scale > 0) {
            Vector2 screen = outputOverride.y > 0 ? (Vector2)outputOverride : new Vector2(Screen.width, Screen.height);
            window = screen / scale;
        } else {
            window = new Vector2(PixelWidth, PixelHeight);
        }
        // Even sizes, so the camera's centre falls on a pixel corner
        int width = Mathf.CeilToInt(window.x * 0.5f - 0.001f) * 2, height = Mathf.CeilToInt(window.y * 0.5f - 0.001f) * 2;
        if (target == null || target.width != width + 2 || target.height != height + 2) {
            if (target != null) {
                world.targetTexture = null;
                target.Release();
                Kill(target);
            }
            // One spare pixel on every side for the sub-pixel scroll
            target = new RenderTexture(width + 2, height + 2, 24) {
                name = "Pixel View", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1,
            };
        }
        world.targetTexture = target;
        world.orthographicSize = (height + 2) * 0.5f / PixelsPerMetre;

        // Snap along the camera's own right/up axes; depth along the view is left alone
        Vector3 position = follow != null && follow.isActiveAndEnabled && Application.isPlaying ? follow.Position : transform.position;
        Quaternion rotation = transform.rotation;
        Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up, forward = rotation * Vector3.forward;
        float r = Vector3.Dot(position, right) * PixelsPerMetre, u = Vector3.Dot(position, up) * PixelsPerMetre;
        float rSnapped = Mathf.Round(r), uSnapped = Mathf.Round(u);
        remainder = new Vector2(r - rSnapped, u - uSnapped);
        if (Application.isPlaying)
            transform.position = (right * rSnapped + up * uSnapped) / PixelsPerMetre + forward * Vector3.Dot(position, forward);
        else
            remainder = Vector2.zero;

        // The window is centred on the target, offset by the leftover scroll; with whole-pixel scaling
        // its corner moves in whole screen pixels, so the upscale is exact point sampling
        origin = new Vector2(width + 2f - window.x, height + 2f - window.y) * 0.5f + remainder;
        if (scale > 0)
            origin = new Vector2(Mathf.Round(origin.x * scale), Mathf.Round(origin.y * scale)) / scale;
        Vector2 shift = origin + window * 0.5f - new Vector2(width + 2f, height + 2f) * 0.5f;

        Shader.SetGlobalVector("_CityCamRight", right);
        Shader.SetGlobalVector("_CityCamUp", up);
        Shader.SetGlobalFloat("_CityPixelsPerMetre", PixelsPerMetre);
        ApplyLean(position, right, width, height);

        presentMaterial.mainTexture = target;
        presentMaterial.SetVector("_Window", new Vector4(origin.x, origin.y, window.x, window.y));
        presentMaterial.SetVector("_SourceSize", new Vector4(width + 2, height + 2, 0f, 0f));
        quad.localScale = new Vector3(Aspect, 1f, 1f);
        present.aspect = Aspect;

        if (sky != null) {
            sky.localPosition = new Vector3(0f, 0f, world.farClipPlane * 0.98f);
            sky.localScale = new Vector3(world.orthographicSize * 2f * (width + 2f) / (height + 2f), world.orthographicSize * 2f, 1f);
        }

        overlay.transform.localPosition = new Vector3(shift.x, shift.y, 0f) / PixelsPerMetre;
        overlay.orthographicSize = window.y * 0.5f / PixelsPerMetre;
        overlay.aspect = Aspect;
    }

    public float LeanStrength(GameSettings.DepthLevel level) =>
        level == GameSettings.DepthLevel.Strong ? strongLean : level == GameSettings.DepthLevel.Subtle ? subtleLean : 0f;

    // The lean is measured from the camera's smooth (unsnapped) position, so it moves as smoothly
    // as the scroll, and from the floor the camera follows (the player's), so that floor never moves;
    // without a follow camera, from the floor fog is measured from (the room's)
    void ApplyLean(Vector3 centre, Vector3 right, int width, int height) {
        float strength = Application.isPlaying ? LeanStrength(GameSettings.Depth) : 0f;
        if (strength <= 0f) {
            DepthLean.Off();
            world.ResetCullingMatrix();
            return;
        }
        DepthLean.Set(new DepthLean.State {
            centre = centre, right = right, strength = strength,
            referenceHeight = follow != null && follow.isActiveAndEnabled ? follow.FocusHeight : -Shader.GetGlobalVector("_CityFogOrigin").z,
        });
        // Scenery far below the floor is pulled in from beyond the screen's sides: cull wider
        float halfHeight = world.orthographicSize, halfWidth = halfHeight * (width + 2f) / (height + 2f);
        float margin = strength * LeanReachBelow * halfWidth;
        world.cullingMatrix = Matrix4x4.Ortho(-halfWidth - margin, halfWidth + margin, -halfHeight, halfHeight, world.nearClipPlane, world.farClipPlane)
                              * world.worldToCameraMatrix;
    }

    // Sky gradient for every pixel view, listed from the top of the screen down (null = none)
    public static void SetSky(Color[] colours) {
        if (current == null || current.sky == null)
            return;
        bool any = colours != null && colours.Length > 0;
        current.sky.gameObject.SetActive(any);
        if (!any)
            return;
        if (current.skyTexture == null || current.skyTexture.height != colours.Length) {
            Kill(current.skyTexture);
            current.skyTexture = new Texture2D(1, colours.Length, TextureFormat.RGBA32, false) {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave,
            };
        }
        for (int i = 0; i < colours.Length; i++)
            current.skyTexture.SetPixel(0, colours.Length - 1 - i, colours[i]);
        current.skyTexture.Apply();
        current.skyMaterial.mainTexture = current.skyTexture;
    }

    // World ray under a screen position (pixels from the bottom left, like Input.mousePosition).
    // It runs through where things are drawn: take a point on it at a known height back to the
    // world with DepthLean.Remove (View.GroundPoint does).
    public Ray ScreenRay(Vector2 screen) {
        if (target == null)
            return world.ScreenPointToRay(screen);
        float x = screen.x / Mathf.Max(1, Screen.width) * window.x + origin.x;
        float y = screen.y / Mathf.Max(1, Screen.height) * window.y + origin.y;
        return world.ViewportPointToRay(new Vector3(x / target.width, y / target.height, 0f));
    }

    // Where a world point is drawn on screen (pixels from the bottom left): ScreenRay's inverse
    public Vector2 WorldToScreen(Vector3 point) {
        Vector3 v = world.WorldToViewportPoint(point);
        if (target == null)
            return world.WorldToScreenPoint(point);
        float x = (v.x * target.width - origin.x) / window.x * Screen.width;
        float y = (v.y * target.height - origin.y) / window.y * Screen.height;
        return new Vector2(x, y);
    }

    // Screen position of a world point through whichever camera draws the world
    public static Vector2 ScreenOf(Vector3 point) {
        if (current != null && current.isActiveAndEnabled && current.world != null)
            return current.WorldToScreen(point);
        Camera camera = Camera.main;
        return camera != null ? (Vector2)camera.WorldToScreenPoint(point) : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
    }

    // Renders the composed frame (pixel world + overlay) at any size; used for screenshots
    public Texture2D Capture(int width, int height) {
        if (present == null)
            return null;
        outputOverride = new Vector2Int(width, height);
        Refresh();
        var output = RenderTexture.GetTemporary(width, height, 24);
        present.targetTexture = output;
        // Twice: URP's first frame after a scene opens has no lights or shadow maps yet
        for (int pass = 0; pass < 2; pass++) {
            world.Render();
            present.Render();
        }
        RenderTexture.active = output;
        var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
        texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        texture.Apply();
        RenderTexture.active = null;
        present.targetTexture = null;
        present.ResetAspect();
        RenderTexture.ReleaseTemporary(output);
        outputOverride = Vector2Int.zero;
        Refresh();
        return texture;
    }
}
