using UnityEngine;

// An 8-direction animated character from a sprite sheet, like Assets/hero_sheet.png.
//
// Expected layout: one row per facing direction, one column per animation frame.
// hero_sheet is 3 columns x 8 rows of 32x40 pixel frames:
//   columns: step, stand, step   (walking plays them as 0, 1, 2, 1)
//   rows:    Down, Down-Left, Left, Up-Left, Up, Up-Right, Right, Down-Right
public class SpriteSheetCharacter : PixelSprite
{
    protected override bool FadesNearPlayer => false; // characters stay solid, so the player and party are always visible

    // Listed counterclockwise starting from Right, the same order angles go in math (0 deg = right, 90 deg = up).
    public enum Facing { Right, UpRight, Up, UpLeft, Left, DownLeft, Down, DownRight }

    [Header("Sheet")]
    [Tooltip("Needs Read/Write enabled in its import settings. Files ending in _sheet get that automatically.")]
    public Texture2D sheet;
    public int columns = 3;
    public int rows = 8;
    [Tooltip("Which sheet row (0 = top) holds each direction, in this order:\n" +
             "Right, Up-Right, Up, Up-Left, Left, Down-Left, Down, Down-Right")]
    public int[] directionRows = { 6, 5, 4, 3, 2, 1, 0, 7 };

    [Header("Animation")]
    public Facing facing = Facing.Down;
    [Tooltip("Column shown when standing still.")]
    public int idleColumn = 1;
    [Tooltip("Columns played in a loop while walking.")]
    public int[] walkCycle = { 0, 1, 2, 1 };
    public float walkFramesPerSecond = 8f;

    Texture2D texture;
    Vector3 worldDirection = Vector3.back; // the way we last moved, in world space (back = toward the default camera)
    bool walking;
    float walkTime;
    Transform lookTarget; // faced while standing still (see FaceToward)

    public override void FaceToward(Transform target) => lookTarget = target;

    public override void SetVelocity(Vector3 velocity)
    {
        walking = velocity.sqrMagnitude > 0.01f;
        // Remember the direction in the *world*, and keep it when we stop. The facing is worked out
        // every frame from the camera, so spinning the camera makes the sprite swap to a new angle.
        if (walking) worldDirection = velocity;
    }

    void UpdateFacing()
    {
        // Standing still with something to look at? Turn toward it (and keep facing that way afterwards).
        if (lookTarget && !walking)
        {
            Vector3 toTarget = lookTarget.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.01f) worldDirection = toTarget;
        }

        // Work out which way we're pointing *on screen*: x = right, y = up (away from the camera).
        Camera cam = Camera.main;
        if (!cam) return;
        float x = Vector3.Dot(worldDirection, cam.transform.right);
        float y = Vector3.Dot(worldDirection, Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized);

        // Turn that into an angle and snap it to the nearest of 8 slices of 45 degrees.
        float angle = Mathf.Atan2(y, x) * Mathf.Rad2Deg; // -180..180, 0 = right
        int slice = Mathf.RoundToInt(angle / 45f);        // -4..4
        facing = (Facing)((slice + 8) % 8);               // wrap negatives: -1 (down-right) becomes 7
    }

    protected override void Generate()
    {
        texture = null;
        if (!sheet) return;
        if (!sheet.isReadable)
        {
            Debug.LogWarning($"'{sheet.name}' needs Read/Write enabled in its import settings.", this);
            return;
        }
        // Run the sheet through the same pipeline as the generated art, so it gets the
        // same smooth, shimmer-free filtering (see PixelArt.Upscale).
        texture = MakeTexture(PixelArt.FromTexture(sheet));
        ShowFrame(idleColumn, directionRows[(int)facing]);
    }

    protected override void LateUpdate()
    {
        if (texture)
        {
            if (Application.isPlaying) UpdateFacing();
            int column = idleColumn;
            if (walking && Application.isPlaying)
            {
                walkTime += Time.deltaTime;
                column = walkCycle[(int)(walkTime * walkFramesPerSecond) % walkCycle.Length];
            }
            else walkTime = 0f;

            ShowFrame(column, directionRows[(int)facing]);
        }
        base.LateUpdate();
    }

    void ShowFrame(int column, int row)
    {
        float width = 1f / columns, height = 1f / rows;
        // Texture coordinates start at the bottom, but sheet rows are counted from the top.
        Show(texture, new Rect(column * width, (rows - 1 - row) * height, width, height));
    }
}
