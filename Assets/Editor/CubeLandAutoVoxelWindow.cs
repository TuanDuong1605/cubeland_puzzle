#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class CubeLandAutoVoxelWindow : EditorWindow
{
    [SerializeField] private GameObject sourceModel;
    [SerializeField, Range(8, 64)] private int resolution = 24;
    [SerializeField] private float paddingVoxels = 1f;
    [SerializeField] private bool exportAllInteriorBlocks = true;
    [SerializeField] private string levelName = "AutoVoxel_Animal";
    [SerializeField] private string outputFileName = "AutoVoxel_Animal.json";

    [MenuItem("Cube Land/Auto Voxel Generator")]
    public static void Open()
    {
        GetWindow<CubeLandAutoVoxelWindow>("Auto Voxel Generator");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Cube Land - Automatic Model to Voxel JSON", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Select a closed, watertight 3D model with a MeshFilter/MeshRenderer. " +
            "The tool samples the model into a cubic grid and exports the existing Voxel JSON shape. " +
            "For best results, use a single closed mesh or a model whose child meshes overlap cleanly.",
            MessageType.Info);

        sourceModel = (GameObject)EditorGUILayout.ObjectField("Source Model", sourceModel, typeof(GameObject), true);
        resolution = EditorGUILayout.IntSlider("Resolution", resolution, 8, 64);
        paddingVoxels = EditorGUILayout.Slider("Padding (voxels)", paddingVoxels, 0f, 3f);
        levelName = EditorGUILayout.TextField("Level Name", levelName);
        outputFileName = EditorGUILayout.TextField("Output JSON", outputFileName);

        EditorGUILayout.HelpBox(
            "Resolution controls the longest side of the model. Higher values preserve more detail but create more cubes. " +
            "Texture sampling requires the texture's Read/Write option to be enabled in its import settings.",
            MessageType.None);

        using (new EditorGUI.DisabledScope(sourceModel == null))
        {
            if (GUILayout.Button("Generate Voxel JSON", GUILayout.Height(34)))
                Generate();
        }
    }

    private struct Triangle
    {
        public Vector3 a, b, c;
        public Vector2 uvA, uvB, uvC;
        public Color fallbackColor;
        public Texture2D texture;
        public Triangle(Vector3 a, Vector3 b, Vector3 c, Vector2 uvA, Vector2 uvB, Vector2 uvC, Color fallbackColor, Texture2D texture)
        {
            this.a = a; this.b = b; this.c = c;
            this.uvA = uvA; this.uvB = uvB; this.uvC = uvC;
            this.fallbackColor = fallbackColor; this.texture = texture;
        }
    }

    [Serializable] private class VoxelLevel
    {
        public string levelName;
        public int sizeX, sizeY, sizeZ;
        public List<VoxelBlock> blocks = new List<VoxelBlock>();
    }

    [Serializable] private class VoxelBlock
    {
        public int x, y, z;
        public string colorName;
        // New field: older JSON readers safely ignore it.
        public bool isOuter;
    }

    private void Generate()
    {
        if (sourceModel == null) return;

        var filters = sourceModel.GetComponentsInChildren<MeshFilter>();
        var renderers = sourceModel.GetComponentsInChildren<MeshRenderer>();
        if (filters.Length == 0)
        {
            EditorUtility.DisplayDialog("No mesh found",
                "The selected model has no MeshFilter. Import an FBX/OBJ model or select the object containing its mesh.", "OK");
            return;
        }

        var triangles = new List<Triangle>();
        Bounds bounds = new Bounds(sourceModel.transform.position, Vector3.zero);
        bool hasBounds = false;

        foreach (var mf in filters)
        {
            if (mf.sharedMesh == null) continue;
            var mesh = mf.sharedMesh;
            var verts = mesh.vertices;
            var uvs = mesh.uv;
            Matrix4x4 matrix = mf.transform.localToWorldMatrix;
            var mr = mf.GetComponent<MeshRenderer>();
            Material[] materials = mr != null ? mr.sharedMaterials : Array.Empty<Material>();

            // Important: FBX meshes can have multiple submeshes. Each submesh can
            // use a different material, so do not apply material[0] to every triangle.
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                int[] tris = mesh.GetTriangles(sub);
                Material mat = sub < materials.Length ? materials[sub] : null;
                Texture2D tex = null;
                Color fallback = Color.white;

                if (mat != null)
                {
                    if (mat.HasProperty("_BaseMap")) tex = mat.GetTexture("_BaseMap") as Texture2D;
                    if (tex == null && mat.HasProperty("_MainTex")) tex = mat.GetTexture("_MainTex") as Texture2D;
                    if (mat.HasProperty("_BaseColor")) fallback = mat.GetColor("_BaseColor");
                    else if (mat.HasProperty("_Color")) fallback = mat.color;

                    // Imported FBX materials may point to embedded textures. Try locating
                    // a standalone texture asset with the same name and use it if available.
                    if (tex != null && !tex.isReadable)
                    {
                        string[] guids = AssetDatabase.FindAssets(tex.name + " t:Texture2D");
                        foreach (string guid in guids)
                        {
                            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                            Texture2D candidate = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                            if (candidate != null && candidate.name == tex.name && candidate.isReadable)
                            {
                                tex = candidate;
                                break;
                            }
                        }
                    }
                }

                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    int ia = tris[i], ib = tris[i + 1], ic = tris[i + 2];
                    Vector2 uva = uvs != null && uvs.Length > ia ? uvs[ia] : Vector2.zero;
                    Vector2 uvb = uvs != null && uvs.Length > ib ? uvs[ib] : Vector2.zero;
                    Vector2 uvc = uvs != null && uvs.Length > ic ? uvs[ic] : Vector2.zero;
                    triangles.Add(new Triangle(
                        matrix.MultiplyPoint3x4(verts[ia]),
                        matrix.MultiplyPoint3x4(verts[ib]),
                        matrix.MultiplyPoint3x4(verts[ic]),
                        uva, uvb, uvc, fallback, tex));
                }
            }

            var b = mf.sharedMesh.bounds;
            Vector3 center = matrix.MultiplyPoint3x4(b.center);
            Vector3 ext = Vector3.Scale(b.extents, mf.transform.lossyScale);
            var worldB = new Bounds(center, ext * 2f);
            if (!hasBounds) { bounds = worldB; hasBounds = true; }
            else bounds.Encapsulate(worldB);
        }

        if (triangles.Count == 0 || !hasBounds)
        {
            EditorUtility.DisplayDialog("Empty mesh", "No readable mesh triangles were found.", "OK");
            return;
        }

        float longest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        float voxelSize = longest / resolution;
        voxelSize = Mathf.Max(voxelSize, 0.0001f);
        bounds.Expand(voxelSize * paddingVoxels * 2f);

        int sx = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / voxelSize));
        int sy = Mathf.Max(1, Mathf.CeilToInt(bounds.size.y / voxelSize));
        int sz = Mathf.Max(1, Mathf.CeilToInt(bounds.size.z / voxelSize));
        Vector3 origin = bounds.min;

        // Cap workload to avoid accidental editor freezes.
        long sampleCount = (long)sx * sy * sz;
        if (sampleCount > 600000)
        {
            EditorUtility.DisplayDialog("Resolution too high",
                "This model would require " + sampleCount + " samples. Reduce resolution or scale down the model.", "OK");
            return;
        }

        var occupied = new HashSet<Vector3Int>();
        int total = sx * sy * sz;
        int done = 0;

        try
        {
            for (int x = 0; x < sx; x++)
            {
                for (int y = 0; y < sy; y++)
                {
                    for (int z = 0; z < sz; z++)
                    {
                        done++;
                        if (done % 3000 == 0)
                        {
                            if (EditorUtility.DisplayCancelableProgressBar(
                                "Voxelizing model", "Sampling voxel grid...", (float)done / total))
                                return;
                        }

                        Vector3 p = origin + new Vector3((x + 0.5f) * voxelSize,
                                                         (y + 0.5f) * voxelSize,
                                                         (z + 0.5f) * voxelSize);
                        if (IsInsideByRayParity(p, triangles))
                            occupied.Add(new Vector3Int(x, y, z));
                    }
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        if (occupied.Count == 0)
        {
            EditorUtility.DisplayDialog("No voxels generated",
                "No interior points were detected. The mesh may be open/non-manifold or too thin for this resolution. Try a higher resolution or a closed mesh.", "OK");
            return;
        }

        int texturedTriangles = 0;
        int readableTextureTriangles = 0;
        var unreadableNames = new System.Collections.Generic.HashSet<string>();
        foreach (var tri in triangles)
        {
            if (tri.texture != null)
            {
                texturedTriangles++;
                if (tri.texture.isReadable) readableTextureTriangles++;
                else unreadableNames.Add(tri.texture.name);
            }
        }

        if (texturedTriangles == 0)
        {
            bool continueWithoutTexture = EditorUtility.DisplayDialog(
                "No texture found on mesh materials",
                "The selected mesh triangles do not reference a Texture2D through _BaseMap or _MainTex. " +
                "The JSON would use material tint colors only, which may look nearly white. Continue anyway?",
                "Continue", "Cancel");
            if (!continueWithoutTexture) return;
        }
        else if (readableTextureTriangles == 0)
        {
            string names = string.Join(", ", new System.Collections.Generic.List<string>(unreadableNames).ToArray());
            EditorUtility.DisplayDialog(
                "Texture is not readable",
                "The mesh material references texture(s): " + names + "\\n\\n" +
                "But Unity reports them as not readable. This may be an embedded FBX texture, not the standalone colormap asset you edited. " +
                "Extract the FBX texture/material or assign the standalone colormap texture to the material, then generate again.",
                "OK");
            return;
        }

        var level = new VoxelLevel
        {
            levelName = string.IsNullOrWhiteSpace(levelName) ? sourceModel.name : levelName,
            sizeX = sx, sizeY = sy, sizeZ = sz
        };

        foreach (var pos in occupied)
        {
            bool outer = IsSurfaceVoxel(pos, occupied);
            if (!exportAllInteriorBlocks && !outer) continue;

            level.blocks.Add(new VoxelBlock
            {
                x = pos.x, y = pos.y, z = pos.z,
                colorName = GetColorNameAtVoxel(pos, origin, voxelSize, triangles),
                isOuter = outer
            });
        }

        string folder = Path.Combine(Application.dataPath, "Resources/Levels");
        Directory.CreateDirectory(folder);
        string safeName = string.IsNullOrWhiteSpace(outputFileName) ? "AutoVoxel.json" : outputFileName.Trim();
        if (!safeName.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) safeName += ".json";
        string path = Path.Combine(folder, safeName);
        File.WriteAllText(path, JsonUtility.ToJson(level, true));
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("Voxel JSON generated",
            "Generated " + level.blocks.Count + " voxels.\n\nSaved to:\nAssets/Resources/Levels/" + safeName +
            "\n\nSet CubeLandPrototype's levelResourcePath to:\nLevels/" + Path.GetFileNameWithoutExtension(safeName),
            "OK");
    }

    private static bool IsInsideByRayParity(Vector3 p, List<Triangle> triangles)
    {
        // Slightly skewed ray reduces edge/vertex double hits.
        Vector3 dir = new Vector3(1f, 0.000173f, 0.000319f).normalized;
        int hits = 0;
        for (int i = 0; i < triangles.Count; i++)
            if (RayIntersectsTriangle(p, dir, triangles[i])) hits++;
        return (hits & 1) == 1;
    }

    private static bool RayIntersectsTriangle(Vector3 origin, Vector3 dir, Triangle tri)
    {
        const float eps = 0.000001f;
        Vector3 e1 = tri.b - tri.a;
        Vector3 e2 = tri.c - tri.a;
        Vector3 h = Vector3.Cross(dir, e2);
        float a = Vector3.Dot(e1, h);
        if (a > -eps && a < eps) return false;
        float f = 1f / a;
        Vector3 s = origin - tri.a;
        float u = f * Vector3.Dot(s, h);
        if (u < 0f || u > 1f) return false;
        Vector3 q = Vector3.Cross(s, e1);
        float v = f * Vector3.Dot(dir, q);
        if (v < 0f || u + v > 1f) return false;
        float t = f * Vector3.Dot(e2, q);
        return t > eps;
    }

    private static bool IsSurfaceVoxel(Vector3Int p, HashSet<Vector3Int> occupied)
    {
        return !occupied.Contains(p + Vector3Int.right) ||
               !occupied.Contains(p + Vector3Int.left) ||
               !occupied.Contains(p + Vector3Int.up) ||
               !occupied.Contains(p + Vector3Int.down) ||
               !occupied.Contains(p + new Vector3Int(0, 0, 1)) ||
               !occupied.Contains(p + new Vector3Int(0, 0, -1));
    }

    private static string GetColorNameAtVoxel(Vector3Int pos, Vector3 origin, float voxelSize,
        List<Triangle> triangles)
    {
        Vector3 world = origin + new Vector3((pos.x + 0.5f) * voxelSize,
                                              (pos.y + 0.5f) * voxelSize,
                                              (pos.z + 0.5f) * voxelSize);

        // Find the closest triangle point and interpolate its UV coordinates.
        float bestDistance = float.MaxValue;
        Color sampled = Color.white;
        bool gotTextureColor = false;
        Color fallback = Color.white;

        for (int i = 0; i < triangles.Count; i++)
        {
            Triangle t = triangles[i];
            Vector3 closest = ClosestPointOnTriangle(world, t.a, t.b, t.c, out Vector3 bary);
            float d = (closest - world).sqrMagnitude;
            if (d >= bestDistance) continue;
            bestDistance = d;
            fallback = t.fallbackColor;

            if (t.texture != null && t.texture.isReadable)
            {
                Vector2 uv = t.uvA * bary.x + t.uvB * bary.y + t.uvC * bary.z;
                uv.x = Mathf.Repeat(uv.x, 1f);
                uv.y = Mathf.Repeat(uv.y, 1f);
                try
                {
                    sampled = t.texture.GetPixelBilinear(uv.x, uv.y);
                    sampled.r *= t.fallbackColor.r;
                    sampled.g *= t.fallbackColor.g;
                    sampled.b *= t.fallbackColor.b;
                    gotTextureColor = true;
                }
                catch
                {
                    gotTextureColor = false;
                }
            }
            else
            {
                gotTextureColor = false;
            }
        }

        return NearestPaletteColor(gotTextureColor ? sampled : fallback);
    }

    private static Vector3 ClosestPointOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out Vector3 bary)
    {
        Vector3 ab = b - a;
        Vector3 ac = c - a;
        Vector3 ap = p - a;
        float d1 = Vector3.Dot(ab, ap);
        float d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0f && d2 <= 0f) { bary = new Vector3(1, 0, 0); return a; }

        Vector3 bp = p - b;
        float d3 = Vector3.Dot(ab, bp);
        float d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0f && d4 <= d3) { bary = new Vector3(0, 1, 0); return b; }

        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0f && d1 >= 0f && d3 <= 0f)
        {
            float v = d1 / (d1 - d3);
            bary = new Vector3(1 - v, v, 0);
            return a + v * ab;
        }

        Vector3 cp = p - c;
        float d5 = Vector3.Dot(ab, cp);
        float d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0f && d5 <= d6) { bary = new Vector3(0, 0, 1); return c; }

        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0f && d2 >= 0f && d6 <= 0f)
        {
            float w = d2 / (d2 - d6);
            bary = new Vector3(1 - w, 0, w);
            return a + w * ac;
        }

        float va = d3 * d6 - d5 * d4;
        if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f)
        {
            float w = (d4 - d3) / ((d4 - d3) + (d5 - d6));
            bary = new Vector3(0, 1 - w, w);
            return b + w * (c - b);
        }

        float denom = 1f / (va + vb + vc);
        float v2 = vb * denom;
        float w2 = vc * denom;
        bary = new Vector3(1 - v2 - w2, v2, w2);
        return a + ab * v2 + ac * w2;
    }

    private static string NearestPaletteColor(Color c)
    {
        // Keep these names compatible with the current CubeLandPrototype palette.
        var palette = new Dictionary<string, Color>
        {
            { "White", new Color(0.92f,0.92f,0.90f) },
            { "Black", new Color(0.12f,0.12f,0.13f) },
            { "Red", new Color(0.68f,0.20f,0.22f) },
            { "Dark Red", new Color(0.35f,0.08f,0.10f) },
            { "Orange", new Color(0.92f,0.43f,0.15f) },
            { "Yellow", new Color(0.92f,0.76f,0.22f) },
            { "Green", new Color(0.25f,0.55f,0.32f) },
            { "Blue", new Color(0.22f,0.40f,0.70f) },
            { "Cyan", new Color(0.20f,0.68f,0.72f) },
            { "Purple", new Color(0.48f,0.30f,0.65f) },
            { "Pink", new Color(0.88f,0.48f,0.60f) },
            { "Peach", new Color(0.90f,0.66f,0.50f) }
        };

        string bestName = "White";
        float bestDistance = float.MaxValue;
        foreach (var item in palette)
        {
            float d = (c.r - item.Value.r) * (c.r - item.Value.r) +
                      (c.g - item.Value.g) * (c.g - item.Value.g) +
                      (c.b - item.Value.b) * (c.b - item.Value.b);
            if (d < bestDistance) { bestDistance = d; bestName = item.Key; }
        }
        return bestName;
    }
}
#endif
