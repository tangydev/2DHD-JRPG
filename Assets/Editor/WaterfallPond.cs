using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// A ready-made scene piece: a waterfall pouring off a grassy stone cliff into a pond, with reeds,
// lily pads, spray, fireflies and a cool blue glow.
//  - The sample scene builder adds one.
//  - Tools > 2D-HD > Add Waterfall Pond adds one to whatever scene is open, where the Scene view is looking.
//    It's a normal object after that: move it, delete parts, duplicate it.
public static class WaterfallPond
{
    public const int Width = 6;  // the pond, in tiles
    public const int Depth = 4;
    const int CliffDepth = 2;
    const float CliffHeight = 3f;

    [MenuItem("Tools/2D-HD/Add Waterfall Pond")]
    static void AddToOpenScene()
    {
        // Center it where the Scene view is looking, snapped to whole tiles.
        Vector3 pivot = SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        GameObject pond = Create(new Vector2Int(Mathf.FloorToInt(pivot.x) - Width / 2, Mathf.FloorToInt(pivot.z) - Depth / 2));
        if (!pond) return;
        Undo.RegisterCreatedObjectUndo(pond, "Add Waterfall Pond");
        Selection.activeGameObject = pond;
    }

    // The tile centers it covers (pond, cliff and the cliff's overhang), so other things can stay clear.
    public static IEnumerable<Vector2> Footprint(Vector2Int corner)
    {
        for (int x = -1; x <= Width; x++)
            for (int z = 0; z < Depth + CliffDepth; z++)
                yield return new Vector2(corner.x + x + 0.5f, corner.y + z + 0.5f);
    }

    // 'corner' is the front-left (south-west) corner of the pond, in tiles.
    public static GameObject Create(Vector2Int corner)
    {
        Material rock = LoadMaterial("Rock"), grass = LoadMaterial("Ground"), sprites = LoadMaterial("SpriteLit");
        if (!rock || !grass || !sprites)
        {
            Debug.LogError("The waterfall pond uses the materials made by Tools > 2D-HD > Build Sample Scene. Build it once first.");
            return null;
        }

        var root = new GameObject("Waterfall Pond").transform;
        root.position = new Vector3(corner.x, 0f, corner.y);
        float middle = Width / 2f;

        // --- Cliff: a block of stone behind the pond (one tile wider on each side) with a grassy cap ---
        var cliff = Box("Cliff", root, new Vector3(middle, CliffHeight / 2f, Depth + CliffDepth / 2f),
                        new Vector3(Width + 2, CliffHeight, CliffDepth), rock);
        var stone = cliff.AddComponent<SurfaceTexture>();
        stone.pattern = SurfaceTexture.Pattern.Stone;
        stone.seed = 7;
        stone.color = new Color(0.5f, 0.52f, 0.55f);
        stone.Refresh();

        var cap = Box("Grass Cap", root, new Vector3(middle, CliffHeight, Depth + CliffDepth / 2f),
                      new Vector3(Width + 2.25f, 0.25f, CliffDepth + 0.25f), grass);
        Object.DestroyImmediate(cap.GetComponent<Collider>()); // too high up to block any tiles
        cap.AddComponent<SurfaceTexture>(); // grass

        // Two trees up on the cliff. No colliders: nobody can get up there.
        for (int i = 0; i < 2; i++)
        {
            var tree = new GameObject("Cliff Tree");
            tree.transform.SetParent(root, false);
            tree.transform.localPosition = new Vector3(i == 0 ? 0.5f : Width - 0.5f, CliffHeight + 0.125f, Depth + 1.5f);
            var sprite = tree.AddComponent<TreeSprite>();
            sprite.seed = 100 + i;
            sprite.quad = SampleSceneBuilder.CreateQuad(tree.transform, sprites);
            sprite.Refresh();
        }

        // --- Water ---
        var pond = Quad("Pond", root, new Vector3(middle, 0.03f, Depth / 2f), Quaternion.Euler(90f, 0f, 0f),
                        new Vector3(Width, Depth, 1f), WaterMaterial("Water", waterfall: false));
        var pondWater = pond.AddComponent<WaterSurface>();
        pondWater.seed = corner.x * 31 + corner.y;
        pondWater.Refresh();

        // Falls from the top of the grass cap down into the back of the pond, just in front of the cliff.
        float fallHeight = CliffHeight + 0.125f;
        var falls = Quad("Waterfall", root, new Vector3(middle, fallHeight / 2f, Depth - 0.02f), Quaternion.identity,
                         new Vector3(2f, fallHeight, 1f), WaterMaterial("Waterfall", waterfall: true));
        var fallsWater = falls.AddComponent<WaterSurface>();
        fallsWater.kind = WaterSurface.Kind.Waterfall;
        fallsWater.Refresh();

        // --- Plants ---
        Vector3[] reedSpots = { new(0.3f, 0f, 0.6f), new(Width - 0.4f, 0f, 0.9f), new(0.2f, 0f, Depth - 0.8f), new(Width - 0.3f, 0f, Depth - 0.6f) };
        for (int i = 0; i < reedSpots.Length; i++)
        {
            var reeds = new GameObject("Reeds");
            reeds.transform.SetParent(root, false);
            reeds.transform.localPosition = reedSpots[i];
            var sprite = reeds.AddComponent<ReedSprite>();
            sprite.seed = i;
            sprite.quad = SampleSceneBuilder.CreateQuad(reeds.transform, sprites);
            sprite.Refresh();
        }

        Vector3[] padSpots = { new(2f, 0.045f, 1.6f), new(3.3f, 0.045f, 1f), new(4.1f, 0.045f, 2.2f) };
        for (int i = 0; i < padSpots.Length; i++)
        {
            var pad = new GameObject("Lily Pad");
            pad.transform.SetParent(root, false);
            pad.transform.SetLocalPositionAndRotation(padSpots[i], Quaternion.Euler(90f, i * 137f, 0f)); // lying flat, each turned differently
            var sprite = pad.AddComponent<LilyPadSprite>();
            sprite.seed = i;
            sprite.faceCamera = false;
            sprite.castShadow = false;
            sprite.quad = SampleSceneBuilder.CreateQuad(pad.transform, sprites);
            sprite.Refresh();
        }

        // --- A cool blue glow at the foot of the falls, to contrast with the warm torches ---
        var glow = new GameObject("Pool Glow").AddComponent<Light>();
        glow.transform.SetParent(root, false);
        glow.transform.localPosition = new Vector3(middle, 0.8f, Depth - 0.8f);
        glow.type = LightType.Point;
        glow.color = new Color(0.45f, 0.8f, 1f);
        glow.intensity = 2.5f;
        glow.range = 5f;
        glow.shadows = LightShadows.None;
        glow.gameObject.AddComponent<NightOnly>();

        // --- Spray: pixel-sized droplets thrown up where the water lands ---
        var spray = Particles("Spray", root, new Vector3(middle, 0.1f, Depth - 0.1f), GlowMaterial("Spray", new Color(0.8f, 0.92f, 1f) * 1.2f));
        var sprayMain = spray.main;
        sprayMain.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        sprayMain.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.2f);
        sprayMain.startSize = 1f / PixelSprite.PixelsPerUnit; // one art pixel
        sprayMain.gravityModifier = 0.8f;
        sprayMain.maxParticles = 150;
        var sprayEmission = spray.emission;
        sprayEmission.rateOverTime = 45f;
        var sprayShape = spray.shape;
        sprayShape.shapeType = ParticleSystemShapeType.Cone;
        sprayShape.angle = 30f;
        sprayShape.radius = 0.8f;
        sprayShape.rotation = new Vector3(-100f, 0f, 0f); // point up, tipped slightly away from the cliff
        sprayShape.scale = new Vector3(1f, 0.15f, 1f);    // a wide, thin strip along the foot of the falls

        // --- Fireflies: drifting specks, bright enough for Bloom to make them glow ---
        var flies = Particles("Fireflies", root, new Vector3(middle, 0.9f, Depth / 2f), GlowMaterial("Firefly", new Color(1f, 0.95f, 0.45f) * 5f));
        flies.gameObject.AddComponent<NightOnly>(); // they only come out at night
        var fliesMain = flies.main;
        fliesMain.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
        fliesMain.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
        fliesMain.startSize = 1f / PixelSprite.PixelsPerUnit;
        fliesMain.maxParticles = 30;
        fliesMain.simulationSpace = ParticleSystemSimulationSpace.World;
        var fliesEmission = flies.emission;
        fliesEmission.rateOverTime = 5f;
        var fliesShape = flies.shape;
        fliesShape.shapeType = ParticleSystemShapeType.Box;
        fliesShape.scale = new Vector3(Width + 2, 1.5f, Depth + 1);
        var wander = flies.noise; // noise makes them meander instead of flying in straight lines
        wander.enabled = true;
        wander.strength = 0.5f;
        wander.frequency = 0.3f;
        wander.scrollSpeed = 0.2f;
        var blink = flies.sizeOverLifetime; // grow in, then shrink out, like a slow blink
        blink.enabled = true;
        blink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.2f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));

        return root.gameObject;
    }

    static Material LoadMaterial(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/{name}.mat");

    // Water materials are only made the first time, so your tweaks to them are kept.
    static Material WaterMaterial(string name, bool waterfall)
    {
        Material material = LoadMaterial(name);
        if (material) return material;
        material = new Material(Shader.Find("2DHD/PixelWater"));
        if (waterfall)
        {
            material.SetFloat("_Waterfall", 1f);
            material.EnableKeyword("_WATERFALL");
            material.SetFloat("_Glow", 0.25f); // a little self-lit, so it reads at night
        }
        AssetDatabase.CreateAsset(material, $"Assets/Materials/{name}.mat");
        return material;
    }

    // Plain unlit squares in one color. A color brighter than white makes Bloom pick them up.
    static Material GlowMaterial(string name, Color color)
    {
        Material material = LoadMaterial(name);
        if (material) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        material.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(material, $"Assets/Materials/{name}.mat");
        return material;
    }

    static GameObject Box(string name, Transform parent, Vector3 localPosition, Vector3 size, Material material)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPosition;
        box.transform.localScale = size;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
        return box;
    }

    static GameObject Quad(string name, Transform parent, Vector3 localPosition, Quaternion localRotation, Vector3 size, Material material)
    {
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(parent, false);
        quad.transform.SetLocalPositionAndRotation(localPosition, localRotation);
        quad.transform.localScale = size;
        var renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off; // water doesn't cast shadows
        return quad;
    }

    static ParticleSystem Particles(string name, Transform parent, Vector3 localPosition, Material material)
    {
        var particles = new GameObject(name);
        particles.transform.SetParent(parent, false);
        particles.transform.localPosition = localPosition;
        var system = particles.AddComponent<ParticleSystem>();
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return system;
    }
}
