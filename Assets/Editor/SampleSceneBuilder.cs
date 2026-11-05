using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// One-click setup: menu Tools > 2D-HD > Build Sample Scene.
// It creates a normal scene with everything wired up. After that, edit it like any other scene:
// move/duplicate trees, tweak components in the Inspector, adjust the Global Volume, etc.
public static class SampleSceneBuilder
{
    const string ScenePath = "Assets/Scenes/Overworld.unity";
    const string HeroSheetPath = "Assets/hero_sheet.png";
    const string ChefSheetPath = "Assets/chef_sheet.png";

    [MenuItem("Tools/2D-HD/Build Sample Scene")]
    static void Build()
    {
        if (!EditorUtility.DisplayDialog("Build Sample Scene",
                $"This creates (or overwrites) {ScenePath} and its materials. Continue?", "Build", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        Material spriteMaterial = CreateMaterial("SpriteLit", Color.white, sprite: true);
        Material groundMaterial = CreateMaterial("Ground", Color.white, sprite: false);
        Material rockMaterial = CreateMaterial("Rock", Color.white, sprite: false);
        Material flameMaterial = CreateMaterial("Flame", Color.white, sprite: true);
        flameMaterial.SetFloat("_Glow", 4f);        // brighter than white, so Bloom picks it up
        flameMaterial.SetFloat("_RimStrength", 0f); // it's the light source, so no rim

        // --- Night sky: generated pixel-art skybox ---
        var sky = new GameObject("Sky").AddComponent<PixelSky>();
        sky.shader = Shader.Find("Skybox/PixelSky");
        sky.moon = false; // the day/night cycle moves its own moon across the sky
        sky.Refresh();

        // --- Lighting: one directional light that's the sun by day and the moon by night ---
        var skyLight = new GameObject("Sun and Moon").AddComponent<Light>();
        skyLight.type = LightType.Directional;
        skyLight.shadows = LightShadows.Soft;
        skyLight.shadowStrength = 0.75f; // shadows aren't pitch black
        RenderSettings.sun = skyLight;
        RenderSettings.ambientMode = AmbientMode.Flat;

        // Haze: distant things fade into the sky's horizon color, which hides the edge of the world.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 25f;
        RenderSettings.fogEndDistance = 65f;

        // --- Day and night: moves the sun and moon, and sets the light, ambient, fog and sky to match ---
        var cycle = new GameObject("Day Night Cycle").AddComponent<DayNightCycle>();
        cycle.skyLight = skyLight;
        cycle.sky = sky;
        cycle.Apply();

        // --- Ground ---
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(10f, 1f, 10f); // 100 x 100 units
        ground.GetComponent<MeshRenderer>().sharedMaterial = groundMaterial;
        ground.AddComponent<SurfaceTexture>();

        // Spots already used, so rocks and trees don't land on torches (or each other).
        Vector2[] torchSpots = { new(-1.5f, 2.5f), new(4.5f, -0.5f), new(-4.5f, -2.5f), new(1.5f, 7.5f), new(8.5f, 4.5f), new(-8.5f, 5.5f) };
        var taken = new List<Vector2>(torchSpots);
        bool IsFree(Vector2 p) => taken.All(t => Vector2.Distance(t, p) > 2f);

        // --- A waterfall pouring off a grassy cliff into a pond (see WaterfallPond.cs) ---
        var pondCorner = new Vector2Int(-8, 7);
        WaterfallPond.Create(pondCorner);
        taken.AddRange(WaterfallPond.Footprint(pondCorner));

        // --- A three-level mountain with a path spiraling up to a torch on the summit (see Mountain.cs) ---
        var mountainCorner = new Vector2Int(4, 6);
        Mountain.Create(mountainCorner);
        taken.AddRange(Mountain.Footprint(mountainCorner));

        // --- Player: the hero sprite sheet if there is one, otherwise the generated character ---
        var player = new GameObject("Player");
        player.transform.position = new Vector3(0.5f, 0f, 0.5f); // middle of a tile
        PixelSprite playerSprite;
        var heroSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(HeroSheetPath);
        if (heroSheet)
        {
            var hero = player.AddComponent<SpriteSheetCharacter>();
            hero.sheet = heroSheet;
            hero.footPadding = 1;
            playerSprite = hero;
        }
        else playerSprite = player.AddComponent<CharacterSprite>();
        playerSprite.quad = CreateQuad(player.transform, spriteMaterial);
        playerSprite.Refresh(); // redraw now that its settings are filled in
        var playerController = player.AddComponent<PlayerController>();
        playerController.sprite = playerSprite;

        // --- A slime party member that follows one step behind you, Dragon Quest style ---
        var slime = new GameObject("Slime");
        slime.transform.position = new Vector3(0.5f, 0f, -0.5f); // the tile behind the player
        var slimeSprite = slime.AddComponent<SlimeSprite>();
        slimeSprite.footPadding = 1;
        slimeSprite.quad = CreateQuad(slime.transform, spriteMaterial);
        slimeSprite.Refresh();
        var follower = slime.AddComponent<PartyFollower>();
        follower.leader = playerController;
        follower.sprite = slimeSprite;
        // It glows softly, so a little pool of blue light follows you around at night
        // (and gives the hero a blue rim light from behind).
        var slimeGlow = new GameObject("Glow").AddComponent<Light>();
        slimeGlow.transform.SetParent(slime.transform, false);
        slimeGlow.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        slimeGlow.type = LightType.Point;
        slimeGlow.color = new Color(0.4f, 0.8f, 1f);
        slimeGlow.intensity = 1.2f;
        slimeGlow.range = 3f;
        slimeGlow.shadows = LightShadows.None;
        slimeGlow.gameObject.AddComponent<NightOnly>();

        // --- A chef NPC who wanders around near a torch (see NpcWander and NpcCreator) ---
        var chefSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(ChefSheetPath);
        if (chefSheet)
        {
            var chefHome = new Vector2(-3.5f, -4.5f);
            taken.Add(chefHome); // keep trees off his home tile
            NpcCreator.Create(chefSheet, new Vector3(chefHome.x, 0f, chefHome.y), spriteMaterial);
        }

        // --- Trees: two near the start so you can see shadows right away, the rest scattered ---
        var trees = new GameObject("Trees").transform;
        Random.InitState(42);
        for (int i = 0; i < 20; i++)
        {
            Vector2 p;
            if (i == 0) p = new Vector2(2.5f, 2f);
            else if (i == 1) p = new Vector2(-3f, 3.5f);
            else do p = Random.insideUnitCircle * 25f; while (p.magnitude < 4f || !IsFree(p));
            // Snap to the middle of a tile (tile centers are at x.5), so each tree blocks exactly one tile.
            p = new Vector2(Mathf.Floor(p.x) + 0.5f, Mathf.Floor(p.y) + 0.5f);
            taken.Add(p);

            var sprite = CreateTree(trees, new Vector3(p.x, 0f, p.y), i, spriteMaterial);
            sprite.leaves = Color.HSVToRGB(Random.Range(0.22f, 0.33f), Random.Range(0.5f, 0.7f), Random.Range(0.5f, 0.65f));
            sprite.Refresh();
        }

        // --- A few 3D rocks with a pixel-art stone texture, to mix real geometry with the sprites ---
        var rocks = new GameObject("Rocks").transform;
        for (int i = 0; i < 6; i++)
        {
            var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rock.name = "Rock";
            rock.transform.SetParent(rocks);
            var size = new Vector3(Random.Range(0.6f, 1.6f), Random.Range(0.4f, 1f), Random.Range(0.6f, 1.6f));
            Vector2 p;
            do p = Random.insideUnitCircle.normalized * Random.Range(5f, 18f); while (!IsFree(p));
            p = new Vector2(Mathf.Floor(p.x) + 0.5f, Mathf.Floor(p.y) + 0.5f);
            taken.Add(p);
            rock.transform.SetPositionAndRotation(new Vector3(p.x, size.y * 0.5f, p.y), Quaternion.Euler(0f, Random.Range(0f, 90f), 0f));
            rock.transform.localScale = size;
            rock.GetComponent<MeshRenderer>().sharedMaterial = rockMaterial;
            var stone = rock.AddComponent<SurfaceTexture>();
            stone.pattern = SurfaceTexture.Pattern.Stone;
            stone.seed = i;
            stone.color = new Color(0.55f, 0.55f, 0.6f);
            stone.Refresh();
        }

        // --- Torches: a warm flickering light on the ground, plus a glowing flame for Bloom to grab ---
        var torches = new GameObject("Torches").transform;
        foreach (var spot in torchSpots) CreateTorch(torches, new Vector3(spot.x, 0f, spot.y), spriteMaterial, flameMaterial);

        // --- Post processing: tilt-shift depth of field, bloom, vignette, color grading ---
        var volume = new GameObject("Global Volume").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = CreateVolumeProfile();

        // --- Camera: perspective with a narrow field of view, which flattens the 3D a bit ---
        var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = cameraObject.AddComponent<Camera>();
        cam.fieldOfView = 25f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 300f;
        cam.clearFlags = CameraClearFlags.Skybox; // the Night Sky object provides the skybox
        cam.backgroundColor = new Color(0.55f, 0.7f, 0.85f);
        cameraObject.AddComponent<AudioListener>();
        var cameraData = cam.GetUniversalAdditionalCameraData();
        cameraData.renderPostProcessing = true;
        cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var cameraController = cameraObject.AddComponent<CameraController>();
        cameraController.target = player.transform;
        cameraController.volume = volume;
        cameraController.SnapToTarget();

        CreatePauseMenu();

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = EditorBuildSettings.scenes
            .Where(s => s.path != ScenePath)
            .Prepend(new EditorBuildSettingsScene(ScenePath, true))
            .ToArray();
        Debug.Log($"Built {ScenePath}. Press Play!");
    }

    // Everything uses the PixelLit shader (Assets/Shaders/PixelLit.shader): lighting in flat
    // per-pixel steps, rim light on sprites. Tweak its settings on the material in Assets/Materials.
    static Material CreateMaterial(string name, Color color, bool sprite)
    {
        var material = new Material(Shader.Find("2DHD/PixelLit"));
        material.SetColor("_BaseColor", color);
        if (sprite)
        {
            material.SetFloat("_ReceiveShadows", 0f); // sprites would be striped by their own shadow-casting twin
            material.EnableKeyword("_RECEIVE_SHADOWS_OFF");
        }
        else
        {
            // Ground and 3D objects: texture and lighting laid out in a grid of world-sized pixels
            // (filled in by their SurfaceTexture), the same size as the sprites' pixels.
            material.SetFloat("_WorldPixels", 1f);
            material.EnableKeyword("_WORLD_PIXELS");
            material.SetFloat("_PixelsPerUnit", PixelSprite.PixelsPerUnit);
        }

        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        AssetDatabase.CreateAsset(material, $"Assets/Materials/{name}.mat");
        return material;
    }

    // A tree that blocks its tile. 'position' is where its trunk meets the ground.
    internal static TreeSprite CreateTree(Transform parent, Vector3 position, int seed, Material spriteMaterial)
    {
        var tree = new GameObject("Tree");
        tree.transform.SetParent(parent);
        tree.transform.position = position;
        var trunk = tree.AddComponent<CapsuleCollider>();
        trunk.radius = 0.3f;
        trunk.height = 2f;
        trunk.center = new Vector3(0f, 1f, 0f);
        var sprite = tree.AddComponent<TreeSprite>();
        sprite.seed = seed;
        sprite.quad = CreateQuad(tree.transform, spriteMaterial);
        sprite.Refresh();
        return sprite;
    }

    internal static void CreateTorch(Transform parent, Vector3 position, Material spriteMaterial, Material flameMaterial)
    {
        var torch = new GameObject("Torch");
        torch.transform.SetParent(parent);
        torch.transform.position = position;
        var post = torch.AddComponent<TorchSprite>();
        post.quad = CreateQuad(torch.transform, spriteMaterial);
        post.Refresh();
        var blocker = torch.AddComponent<CapsuleCollider>(); // blocks its tile, like the trees
        blocker.radius = 0.2f;
        blocker.height = 1.2f;
        blocker.center = new Vector3(0f, 0.6f, 0f);

        var flameObject = new GameObject("Flame");
        flameObject.transform.SetParent(torch.transform, false);
        flameObject.transform.localPosition = new Vector3(0f, 18f / PixelSprite.PixelsPerUnit, 0f); // in the bowl
        var flame = flameObject.AddComponent<FlameSprite>();
        flame.castShadow = false;
        flame.attachTo = post;     // sits 18 pixels up the post's art (in the bowl), leaning along with it
        flame.attachHeight = 18;
        flame.quad = CreateQuad(flameObject.transform, flameMaterial);
        flame.Refresh();

        // Brightness and range set the size of the pool of light; the shader cuts it into rings.
        var light = new GameObject("Light").AddComponent<Light>();
        light.transform.SetParent(torch.transform, false);
        light.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.6f, 0.25f);
        light.intensity = 4f;
        light.range = 6f;
        light.shadows = LightShadows.None;

        torch.AddComponent<Torch>().flameLight = light;
    }

    internal static MeshRenderer CreateQuad(Transform parent, Material material)
    {
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Sprite";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(parent, false);
        var renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        return renderer;
    }

    static VolumeProfile CreateVolumeProfile()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, "Assets/Settings/OverworldVolumeProfile.asset");

        // Bokeh DoF blurs things nearer AND farther than the focus distance. With a tilted camera
        // that means the top and bottom of the screen blur: the tilt-shift look.
        var dof = profile.Add<DepthOfField>(true);
        dof.mode.value = DepthOfFieldMode.Bokeh;
        dof.focusDistance.value = 12f; // CameraController keeps this on the player
        dof.focalLength.value = 90f;   // higher = stronger blur
        dof.aperture.value = 5.6f;     // lower = stronger blur

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.value = 1.3f;  // only really bright things glow (flames), not every lit sprite
        bloom.intensity.value = 1.5f;  // heavy, dreamy glow
        bloom.scatter.value = 0.65f;   // a tighter halo, so it doesn't smear the pixel art
        bloom.tint.value = new Color(1f, 0.9f, 0.8f); // slightly warm
        bloom.highQualityFiltering.value = true;

        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.value = 0.3f;
        vignette.smoothness.value = 0.5f;

        var color = profile.Add<ColorAdjustments>(true);
        color.saturation.value = 15f;
        color.contrast.value = 10f;

        var tonemapping = profile.Add<Tonemapping>(true);
        tonemapping.mode.value = TonemappingMode.Neutral;

        foreach (var component in profile.components)
            AssetDatabase.AddObjectToAsset(component, profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    static void CreatePauseMenu()
    {
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var canvasObject = new GameObject("Pause Menu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Full-screen dark overlay. This is the object the PauseMenu shows and hides.
        var overlay = CreateUIObject("Menu", canvasObject.transform);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.sizeDelta = Vector2.zero;
        overlay.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        var window = CreateUIObject("Window", overlay);
        window.sizeDelta = new Vector2(420f, 340f);
        window.gameObject.AddComponent<Image>().color = new Color(0.1f, 0.12f, 0.22f, 0.95f);
        var layout = window.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(40, 40, 30, 30);
        layout.spacing = 20f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childForceExpandHeight = false;

        var title = CreateText("Title", window, "Paused", 56);
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 80f;

        var pauseMenu = canvasObject.AddComponent<PauseMenu>();
        Button resume = CreateButton("Resume", window);
        Button quit = CreateButton("Quit", window);
        // Persistent listeners show up in the button's OnClick list in the Inspector.
        UnityEventTools.AddPersistentListener(resume.onClick, pauseMenu.Resume);
        UnityEventTools.AddPersistentListener(quit.onClick, pauseMenu.Quit);

        pauseMenu.menu = overlay.gameObject;
        pauseMenu.firstButton = resume;
        overlay.gameObject.SetActive(false);
    }

    static RectTransform CreateUIObject(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    static Text CreateText(string name, Transform parent, string content, int fontSize)
    {
        var text = CreateUIObject(name, parent).gameObject.AddComponent<Text>();
        text.text = content;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        return text;
    }

    static Button CreateButton(string label, Transform parent)
    {
        var rect = CreateUIObject(label + " Button", parent);
        rect.gameObject.AddComponent<Image>(); // white; the Button tints it with the colors below
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 70f;
        var button = rect.gameObject.AddComponent<Button>();
        // Brighter when highlighted/selected so keyboard and gamepad users can see where they are.
        var colors = button.colors;
        colors.normalColor = new Color(0.25f, 0.3f, 0.5f);
        colors.highlightedColor = new Color(0.4f, 0.5f, 0.85f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(0.18f, 0.22f, 0.38f);
        button.colors = colors;

        var text = CreateText("Label", rect, label, 36);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.sizeDelta = Vector2.zero;
        return button;
    }
}
