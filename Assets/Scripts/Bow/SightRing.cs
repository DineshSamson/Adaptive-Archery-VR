using UnityEngine;

public class SightRing : MonoBehaviour
{
    [Header("Position relative to this mount (metres)")]
    public Vector3 ringOffset = new Vector3(-0.04f, 0.03f, 0.10f); // left, up, forward
    public float outerRadius = 0.03f;
    public float tubeRadius = 0.004f;

    [Header("Look")]
    public Color ringColor = new Color(0.12f, 0.12f, 0.12f);
    public Color accentColor = new Color(1f, 0.82f, 0.1f);
    public Material customMaterial;   // optional, overrides the colours

    Transform center;

    // Aim through this point
    public Transform Center
    {
        get
        {
            if (center == null)
            {
                var found = transform.Find("SightGenerated/Ring/Center");
                if (found == null) Build();
                else center = found;
            }
            return center;
        }
    }

    void Awake() { var _ = Center; }

    [ContextMenu("Rebuild ring")]
    public void Build()
    {
        var old = transform.Find("SightGenerated");
        if (old != null) DestroyImmediate(old.gameObject);

        var container = new GameObject("SightGenerated").transform;
        container.SetParent(transform, false);

        // Ring faces +Z so you look through it along the bow's forward axis
        var ring = new GameObject("Ring").transform;
        ring.SetParent(container, false);
        ring.localPosition = ringOffset;

        AddPart(ring, "Outer", Torus(outerRadius, tubeRadius, 32, 8), ringColor, 0.5f);
        AddPart(ring, "Accent",
            Torus(outerRadius - tubeRadius * 2.2f, tubeRadius * 0.45f, 32, 6), accentColor, 0.3f);

        var c = new GameObject("Center").transform;
        c.SetParent(ring, false);
        center = c;

        // Arm from the mount to the nearest edge of the ring
        Vector3 toMount = new Vector3(-ringOffset.x, -ringOffset.y, 0f).normalized;
        Vector3 end = ringOffset + toMount * outerRadius;
        var arm = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        DestroyImmediate(arm.GetComponent<Collider>());
        arm.name = "Arm";
        arm.transform.SetParent(container, false);
        arm.transform.localPosition = end * 0.5f;
        arm.transform.localRotation = Quaternion.FromToRotation(Vector3.up, end.normalized);
        arm.transform.localScale = new Vector3(0.006f, end.magnitude * 0.5f, 0.006f);
        arm.GetComponent<MeshRenderer>().sharedMaterial = MakeMaterial(ringColor, 0.4f);
    }

    void AddPart(Transform parent, string name, Mesh mesh, Color color, float smooth)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = MakeMaterial(color, smooth);
    }

    Material MakeMaterial(Color color, float smooth)
    {
        if (customMaterial != null) return customMaterial;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        var m = new Material(shader);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", 0.8f);
        m.SetFloat("_Smoothness", smooth);
        return m;
    }

    // Low-poly torus lying in the XY plane (axis along Z)
    static Mesh Torus(float R, float r, int seg, int sides)
    {
        var verts = new Vector3[(seg + 1) * (sides + 1)];
        var uvs = new Vector2[verts.Length];
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            for (int j = 0; j <= sides; j++)
            {
                float b = j / (float)sides * Mathf.PI * 2f;
                Vector3 n = radial * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                int idx = i * (sides + 1) + j;
                verts[idx] = radial * R + n * r;
                uvs[idx] = new Vector2(i / (float)seg, j / (float)sides);
            }
        }
        var tris = new int[seg * sides * 6];
        int t = 0;
        for (int i = 0; i < seg; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * (sides + 1) + j, b = a + sides + 1;
                tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
            }
        var mesh = new Mesh { vertices = verts, uv = uvs, triangles = tris };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}