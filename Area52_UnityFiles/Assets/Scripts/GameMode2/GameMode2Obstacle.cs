using UnityEngine;

/*
 * One floating piece of furniture in game mode 2
 * Made in code by GameMode2FurnitureSpawner - you don't put this on anything yourself
 * The piece's model is a child of this object, centered on it and scaled so it fits in its lane even while it spins
 * Its hit box is the model's box, which turns with it
*/

public class GameMode2Obstacle : MonoBehaviour
{
    // Half the size of the model's box (its hit box), in this object's own space
    public Vector3 HalfExtents { get; private set; }

    // True once it has hit the player, so one piece can only cost one heart
    public bool HasHit { get; set; }

    private Vector3 spinAxis;
    private float spinSpeed;

    // size = how big the piece is from corner to corner, so it never sticks out of its lane however it's turned
    public void Setup(GameObject model, float size, float minSpin, float maxSpin)
    {
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        GameObject clone = Instantiate(model, transform);
        clone.name = model.name;
        MakeHarmless(clone);

        // The model's box, measured before anything is turned
        Bounds box = new Bounds(transform.position, Vector3.zero);
        bool found = false;
        foreach (Renderer r in clone.GetComponentsInChildren<Renderer>())
        {
            if (r.gameObject.name == "Outline") { r.enabled = false; continue; } // The selection outline copies
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            if (!found) { box = r.bounds; found = true; }
            else box.Encapsulate(r.bounds);
        }
        if (!found || box.size.magnitude < 0.0001f)
        {
            Debug.LogWarning($"GameMode2Obstacle: \"{model.name}\" has no visible model.", this);
            box = new Bounds(transform.position, Vector3.one);
        }

        // Scales the model so its corner-to-corner length = size, and centers it on this object
        float scale = size / box.size.magnitude;
        Vector3 offset = transform.InverseTransformPoint(box.center) - clone.transform.localPosition; // Middle of the model, from the model's pivot
        clone.transform.localScale *= scale;
        clone.transform.localPosition = -offset * scale;

        HalfExtents = box.extents * scale;
        HasHit = false;

        // Starts at a random angle and turns VERY slowly around a random direction
        transform.localRotation = Random.rotation;
        spinAxis = Random.onUnitSphere;
        spinSpeed = Random.Range(minSpin, maxSpin) * (Random.value < 0.5f ? -1f : 1f);
    }

    // Moves left and turns. dt is 0 while the game is paused
    public void Tick(float dt, float speed)
    {
        transform.localPosition += Vector3.left * speed * dt;
        transform.Rotate(spinAxis, spinSpeed * dt, Space.Self);
    }

    // Is a ball (worldPoint, radius) touching this piece's box? shrink < 1 makes the box a bit smaller, to be fair
    public bool Touches(Vector3 worldPoint, float radius, float shrink)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint); // This object's scale is always 1
        Vector3 half = HalfExtents * shrink;
        Vector3 closest = new Vector3(
            Mathf.Clamp(local.x, -half.x, half.x),
            Mathf.Clamp(local.y, -half.y, half.y),
            Mathf.Clamp(local.z, -half.z, half.z));
        return (local - closest).sqrMagnitude < radius * radius;
    }

    // Furniture prefabs come with room scripts and colliders - none of that is wanted here
    private static void MakeHarmless(GameObject clone)
    {
        foreach (MonoBehaviour script in clone.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled = false;
        foreach (Rigidbody body in clone.GetComponentsInChildren<Rigidbody>(true)) Destroy(body);
        foreach (Collider col in clone.GetComponentsInChildren<Collider>(true)) col.enabled = false;
    }
}