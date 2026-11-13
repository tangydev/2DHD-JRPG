using System.Collections.Generic;
using UnityEngine;

// Base class for a flat pixel-art sprite standing in the 3D world (the core trick of 2D-HD).
//
// The sprite is drawn on a child Quad with a lit, alpha-clipped material instead of a SpriteRenderer,
// so it casts and receives real 3D shadows and is lit by the scene's lights.
// [ExecuteAlways] makes it generate in Edit mode too, so you see the real art in the Scene view.
[ExecuteAlways]
public abstract class PixelSprite : MonoBehaviour
{
    public const float PixelsPerUnit = 16f; // 16 art pixels = 1 world unit

    [Tooltip("The child Quad that displays the sprite.")]
    public MeshRenderer quad;

    [Tooltip("Tilt the sprite to face the camera, so it never looks squashed or skewed.")]
    public bool faceCamera = true;

    [Tooltip("Empty pixel rows below the feet in the art. The sprite is lowered by this much so it stands on the ground.")]
    public int footPadding = 0;

    [Tooltip("Cast a shadow on the ground. Turn off for things made of light, like flames.")]
    public bool castShadow = true;

    [Tooltip("Sit partway up another sprite instead of standing on the ground, like a flame in a torch. " +
             "It leans along with that sprite, so it stays on the same spot of its art from any camera angle.")]
    public PixelSprite attachTo;
    [Tooltip("With Attach To: how many art pixels up the other sprite to sit.")]
    public int attachHeight;

    protected bool flipX;

    readonly List<Texture2D> textures = new();
    MaterialPropertyBlock block;
    MeshRenderer shadowQuad;
    Texture2D shown;
    Rect shownUV;
    Vector2 size; // in world units
    bool dirty;
    float opacity = 1f; // 1 = solid, lower = see-through because the player is close

    // Trees, torches and the like turn see-through when the player walks close, so they never hide them.
    // Characters (the player, party members, NPCs) override this to stay solid. Settings are on the CameraController.
    protected virtual bool FadesNearPlayer => true;

    // Subclasses build their texture(s) here using MakeTexture(), then call Show().
    protected abstract void Generate();

    // Characters override this to animate. PlayerController calls it every frame.
    public virtual void SetVelocity(Vector3 velocity) { }

    // Characters override this to turn and face something while standing still, like who they're talking to.
    // Pass null to stop.
    public virtual void FaceToward(Transform target) { }

    // Call this after changing settings from code, so the sprite gets redrawn.
    public void Refresh() => dirty = true;

    protected Texture2D MakeTexture(PixelImage image)
    {
        var texture = PixelArt.ToTexture(image);
        textures.Add(texture);
        return texture;
    }

    protected void Show(Texture2D texture) => Show(texture, new Rect(0f, 0f, 1f, 1f));

    // Shows just part of a texture, like one frame of a sprite sheet.
    // uv is in 0-1 texture coordinates, where (0, 0) is the bottom-left corner.
    protected void Show(Texture2D texture, Rect uv)
    {
        shown = texture;
        shownUV = uv;
        size = new Vector2(texture.width * uv.width, texture.height * uv.height) / (PixelArt.Upscale * PixelsPerUnit);
    }

    // Lets right-click menu actions be undone and saved like normal Inspector edits.
    protected void RecordUndo(string action)
    {
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, action);
#endif
    }

    void OnEnable() => Regenerate();

    void OnDisable()
    {
        DestroyTextures();
        DestroyShadowQuad();
    }

    void DestroyShadowQuad()
    {
        if (!shadowQuad) return;
        if (Application.isPlaying) Destroy(shadowQuad.gameObject);
        else DestroyImmediate(shadowQuad.gameObject);
    }

    // The visible quad turns to face the camera, which would swing its shadow around as you rotate.
    // So the visible quad casts no shadow, and this hidden twin casts it instead, in a fixed orientation.
    MeshRenderer GetShadowQuad()
    {
        if (shadowQuad) return shadowQuad;
        var twin = new GameObject("Shadow") { hideFlags = HideFlags.HideAndDontSave };
        twin.transform.SetParent(transform, false);
        twin.AddComponent<MeshFilter>().sharedMesh = quad.GetComponent<MeshFilter>().sharedMesh;
        shadowQuad = twin.AddComponent<MeshRenderer>();
        shadowQuad.sharedMaterial = quad.sharedMaterial;

        // URP ignores the renderer's receiveShadows flag; only the material's setting counts.
        // Without this, each sprite is striped by the shadow of its own twin.
        quad.sharedMaterial.SetFloat("_ReceiveShadows", 0f);
        quad.sharedMaterial.EnableKeyword("_RECEIVE_SHADOWS_OFF");
        shadowQuad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        return shadowQuad;
    }

    // Called when a value changes in the Inspector. We regenerate a moment later, in LateUpdate,
    // because Unity doesn't like objects being created/destroyed inside OnValidate.
    void OnValidate() => Refresh();

    protected virtual void LateUpdate()
    {
        if (dirty) Regenerate();
        if (!quad || !shown) return;

        // Rotate like the camera.
        Camera cam = Camera.main;
        Quaternion rotation = faceCamera && cam ? cam.transform.rotation : transform.rotation;

        // Where our feet are: on the ground at our position, or partway up the sprite we're attached to.
        // Going up along the leaning sprite (not straight up in the world) keeps us on the same spot of its art.
        Vector3 feet = transform.position;
        float raised = 0f;
        if (attachTo)
        {
            raised = (attachHeight - attachTo.footPadding) / PixelsPerUnit;
            feet = attachTo.transform.position + rotation * Vector3.up * raised;
        }

        // A MaterialPropertyBlock gives this renderer its own texture while every sprite shares one material.
        // _BaseMap_ST is the texture's tiling (xy) and offset (zw), which picks the part of the texture to show.
        block ??= new MaterialPropertyBlock();
        block.SetTexture("_BaseMap", shown);
        block.SetVector("_BaseMap_ST", new Vector4(shownUV.width, shownUV.height, shownUV.x, shownUV.y));
        // How many art pixels the whole texture holds. The PixelLit shader lights one art pixel at a time.
        block.SetVector("_ArtSize", new Vector4(shown.width, shown.height) / PixelArt.Upscale);
        // Camera-facing sprites get the depth of an upright card standing at their feet, so they don't
        // clip into hills (see PixelLit). An attached sprite uses the feet of the sprite it sits on, plus
        // one pixel, so it's a hair in front of it.
        block.SetFloat("_StandUp", faceCamera ? 1f : 0f);
        block.SetFloat("_RaisedBy", attachTo ? raised + 1f / PixelsPerUnit : 0f);
        UpdateOpacity();
        block.SetFloat("_Fade", opacity);
        quad.SetPropertyBlock(block);

        // Stand the quad on its bottom edge (its center is half its height up).
        float centerHeight = size.y * 0.5f - footPadding / PixelsPerUnit;
        quad.transform.SetPositionAndRotation(feet + rotation * Vector3.up * centerHeight, rotation);
        quad.transform.localScale = new Vector3(flipX ? -size.x : size.x, size.y, 1f);
        quad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // The shadow twin sits in the same spot as this quad, so if this quad received shadows
        // it would be shadowed by its own twin (the dark diagonal streaks). Shadows still land on the ground.
        quad.receiveShadows = false;

        if (!castShadow)
        {
            DestroyShadowQuad();
            return;
        }

        // The shadow twin stays upright and fixed, no matter where the camera is.
        // It squarely faces the sun's compass direction, so the shadow is never thin or sheared.
        var shadow = GetShadowQuad();
        shadow.SetPropertyBlock(block);
        Light sun = RenderSettings.sun;
        Quaternion fixedRotation = Quaternion.Euler(0f, sun ? sun.transform.eulerAngles.y : 0f, 0f);
        Vector3 shadowFeet = attachTo ? attachTo.transform.position + Vector3.up * raised : transform.position;
        shadow.transform.SetPositionAndRotation(shadowFeet + fixedRotation * Vector3.up * centerHeight, fixedRotation);
        shadow.transform.localScale = new Vector3(flipX ? -size.x : size.x, size.y, 1f);
    }

    // Glides toward see-through while the player is within the camera's fade radius, and back to solid after.
    void UpdateOpacity()
    {
        if (attachTo) { opacity = attachTo.opacity; return; } // a torch's flame fades with its torch

        CameraController cam = CameraController.Current;
        if (!Application.isPlaying || !FadesNearPlayer || !cam || !cam.target) { opacity = 1f; return; }

        Vector3 offset = transform.position - cam.target.position;
        offset.y = 0f;
        // 0 at the edge of the radius, 1 at half the radius or closer.
        float closeness = Mathf.InverseLerp(cam.fadeRadius, cam.fadeRadius * 0.5f, offset.magnitude);
        // Optionally only fade things between the camera and the player (the ones that could hide them).
        if (cam.fadeOnlyInFront && Vector3.Dot(offset, cam.transform.forward) > 0f) closeness = 0f;

        float targetOpacity = Mathf.Lerp(1f, cam.fadedOpacity, closeness);
        opacity = Mathf.MoveTowards(opacity, targetOpacity, Time.deltaTime / Mathf.Max(cam.fadeTime, 0.01f));
    }

    void Regenerate()
    {
        dirty = false;
        DestroyTextures();
        Generate();
    }

    void DestroyTextures()
    {
        foreach (var texture in textures)
        {
            if (Application.isPlaying) Destroy(texture);
            else DestroyImmediate(texture);
        }
        textures.Clear();
        shown = null;
    }
}
