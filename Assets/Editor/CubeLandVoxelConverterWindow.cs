// CubeLandVoxelConverterWindow.cs
// Put this file in Assets/Editor/. Supports OBJ/FBX material textures via UVs.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public class CubeLandVoxelConverterWindow : EditorWindow
{
    [Serializable] class LevelData { public string levelName; public int sizeX, sizeY, sizeZ; public List<BlockData> blocks = new List<BlockData>(); }
    [Serializable] class BlockData { public int x, y, z; public string colorName; public bool isOuter = true; }

    [SerializeField] GameObject sourceModel;
    [SerializeField] string outputName = "New_Voxel_Level";
    [SerializeField] int resolution = 20;
    [SerializeField] float padding = 0.02f;
    [SerializeField] bool fillInterior = true, createPreview = true;
    Vector2 scroll;

    [MenuItem("Cube Land/Voxel Converter")]
    static void Open() => GetWindow<CubeLandVoxelConverterWindow>("Voxel Converter");

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("Cube Land – Voxel Converter", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("OBJ/FBX converter. Samples material textures through UVs, then applies the Cube Land color palette.", MessageType.Info);
        sourceModel = (GameObject)EditorGUILayout.ObjectField("Source Model", sourceModel, typeof(GameObject), true);
        outputName = EditorGUILayout.TextField("Output File Name", outputName);
        resolution = EditorGUILayout.IntSlider("Resolution (longest side)", resolution, 8, 64);
        padding = EditorGUILayout.Slider("Bounds Padding", padding, 0f, 0.15f);
        fillInterior = EditorGUILayout.Toggle("Fill Interior", fillInterior);
        createPreview = EditorGUILayout.Toggle("Create Preview", createPreview);
        bool busy = EditorApplication.isPlayingOrWillChangePlaymode;
        if (busy) EditorGUILayout.HelpBox("Exit Play Mode before generating.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(!sourceModel || string.IsNullOrWhiteSpace(outputName) || busy))
            if (GUILayout.Button("Generate Voxel + Export JSON", GUILayout.Height(36))) Generate();
        EditorGUILayout.EndScrollView();
    }

    struct Tri
    {
        public Vector3 a, b, c;
        public Vector2 ua, ub, uc, scale, offset;
        public Color vertexColor, materialColor;
        public Texture2D texture;
    }

    void Generate()
    {
        try
        {
            var tris = new List<Tri>();
            Bounds bounds = new Bounds(); bool hasBounds = false;
            foreach (var mf in sourceModel.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh) AddMesh(mf.sharedMesh, mf.transform.localToWorldMatrix, mf.GetComponent<Renderer>(), tris, ref bounds, ref hasBounds);
            foreach (var smr in sourceModel.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var baked = new Mesh(); smr.BakeMesh(baked);
                AddMesh(baked, smr.transform.localToWorldMatrix, smr, tris, ref bounds, ref hasBounds);
                DestroyImmediate(baked);
            }
            if (tris.Count == 0 || !hasBounds) throw new Exception("Không tìm thấy MeshFilter/SkinnedMeshRenderer hợp lệ.");
            bounds.Expand(padding * 2f);
            float cell = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)) / resolution;
            int sx = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / cell));
            int sy = Mathf.Max(1, Mathf.CeilToInt(bounds.size.y / cell));
            int sz = Mathf.Max(1, Mathf.CeilToInt(bounds.size.z / cell));
            Vector3 origin = bounds.min + Vector3.one * (cell * 0.5f);
            var blocks = new List<BlockData>();
            for (int x = 0; x < sx; x++) for (int y = 0; y < sy; y++) for (int z = 0; z < sz; z++)
            {
                Vector3 p = origin + new Vector3(x * cell, y * cell, z * cell);
                bool hit = fillInterior ? Inside(p, tris) : NearSurface(p, tris, cell * 0.72f);
                if (hit) blocks.Add(new BlockData { x = x, y = y, z = z, colorName = Palette(SampleColor(p, tris)), isOuter = true });
            }
            if (blocks.Count == 0) throw new Exception("Không tạo được voxel. Kiểm tra model và mesh.");
            var data = new LevelData { levelName = outputName, sizeX = sx, sizeY = sy, sizeZ = sz, blocks = blocks };
            const string root = "Assets/Resources", folder = "Assets/Resources/Levels";
            if (!AssetDatabase.IsValidFolder(root)) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(root, "Levels");
            string name = Path.GetFileNameWithoutExtension(outputName.Trim());
            string path = Path.Combine(folder, name + ".json");
            File.WriteAllText(path, JsonUtility.ToJson(data, true));
            AssetDatabase.Refresh();
            if (createPreview) Preview(data, cell);
            EditorUtility.DisplayDialog("Voxel Converter", $"Đã tạo {blocks.Count:N0} khối.\nGrid: {sx} × {sy} × {sz}\n{path}", "OK");
        }
        catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Voxel Converter – Error", e.Message, "OK"); }
    }

    static void AddMesh(Mesh mesh, Matrix4x4 matrix, Renderer renderer, List<Tri> output, ref Bounds bounds, ref bool hasBounds)
    {
        if (!mesh.isReadable) throw new Exception($"Mesh '{mesh.name}' chưa bật Read/Write. Chọn model asset > Model > Read/Write > Apply.");
        var vertices = mesh.vertices; var uv = new List<Vector2>(); mesh.GetUVs(0, uv);
        var vc = mesh.colors; Material[] materials = renderer ? renderer.sharedMaterials : Array.Empty<Material>();
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            int[] indices = mesh.GetTriangles(s);
            Material mat = s < materials.Length ? materials[s] : null;
            Color tint = MaterialTint(mat); Texture2D tex = MaterialTexture(mat);
            if (tex && !tex.isReadable) throw new Exception($"Texture '{tex.name}' chưa bật Read/Write. Chọn texture trong Project > bật Read/Write > Apply.");
            Vector2 scale = mat && mat.mainTexture ? mat.mainTextureScale : Vector2.one;
            Vector2 offset = mat && mat.mainTexture ? mat.mainTextureOffset : Vector2.zero;
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                int ia = indices[i], ib = indices[i + 1], ic = indices[i + 2];
                Vector3 a = matrix.MultiplyPoint3x4(vertices[ia]), b = matrix.MultiplyPoint3x4(vertices[ib]), c = matrix.MultiplyPoint3x4(vertices[ic]);
                Color vert = Color.white;
                if (vc != null && vc.Length == vertices.Length) vert = (vc[ia] + vc[ib] + vc[ic]) / 3f;
                output.Add(new Tri { a = a, b = b, c = c, ua = ia < uv.Count ? uv[ia] : Vector2.zero, ub = ib < uv.Count ? uv[ib] : Vector2.zero, uc = ic < uv.Count ? uv[ic] : Vector2.zero, scale = scale, offset = offset, vertexColor = vert, materialColor = tint, texture = tex });
                if (!hasBounds) { bounds = new Bounds(a, Vector3.zero); hasBounds = true; }
                bounds.Encapsulate(a); bounds.Encapsulate(b); bounds.Encapsulate(c);
            }
        }
    }

    static Color MaterialTint(Material m)
    {
        if (!m) return Color.white;
        if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
        if (m.HasProperty("_Color")) return m.GetColor("_Color");
        return Color.white;
    }
    static Texture2D MaterialTexture(Material m)
    {
        if (!m) return null;
        if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") is Texture2D a) return a;
        if (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") is Texture2D b) return b;
        return null;
    }

    static Vector3 Bary(Vector3 p, Tri t)
    {
        Vector3 a = t.a, b = t.b, c = t.c, ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return new Vector3(1, 0, 0);
        Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return new Vector3(0, 1, 0);
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) { float v = d1 / (d1 - d3); return new Vector3(1 - v, v, 0); }
        Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return new Vector3(0, 0, 1);
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) { float w = d2 / (d2 - d6); return new Vector3(1 - w, 0, w); }
        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0) { float w = (d4 - d3) / ((d4 - d3) + (d5 - d6)); return new Vector3(0, 1 - w, w); }
        float inv = 1f / (va + vb + vc), v2 = vb * inv, w2 = vc * inv;
        return new Vector3(1 - v2 - w2, v2, w2);
    }
    static float Distance2(Vector3 p, Tri t)
    {
        Vector3 q = Bary(p, t); Vector3 closest = t.a * q.x + t.b * q.y + t.c * q.z;
        return (p - closest).sqrMagnitude;
    }
    static bool RayHit(Vector3 o, Tri t)
    {
        Vector3 d = Vector3.right, e1 = t.b - t.a, e2 = t.c - t.a, h = Vector3.Cross(d, e2);
        float det = Vector3.Dot(e1, h); if (Mathf.Abs(det) < 1e-7f) return false;
        float f = 1f / det; Vector3 s = o - t.a; float u = f * Vector3.Dot(s, h); if (u < 0 || u > 1) return false;
        Vector3 q = Vector3.Cross(s, e1); float v = f * Vector3.Dot(d, q); if (v < 0 || u + v > 1) return false;
        return f * Vector3.Dot(e2, q) > 1e-6f;
    }
    static bool Inside(Vector3 p, List<Tri> tris)
    {
        int count = 0; foreach (var t in tris) if (RayHit(p, t)) count++;
        return (count & 1) == 1 || NearSurface(p, tris, 0.0001f);
    }
    static bool NearSurface(Vector3 p, List<Tri> tris, float dist)
    {
        float d2 = dist * dist; foreach (var t in tris) if (Distance2(p, t) <= d2) return true; return false;
    }
    static Color SampleColor(Vector3 p, List<Tri> tris)
    {
        float best = float.MaxValue; Tri chosen = default; Vector3 bary = Vector3.zero;
        foreach (var t in tris) { Vector3 b = Bary(p, t); Vector3 q = t.a * b.x + t.b * b.y + t.c * b.z; float d = (p - q).sqrMagnitude; if (d < best) { best = d; chosen = t; bary = b; } }
        Color color = chosen.materialColor * chosen.vertexColor;
        if (chosen.texture)
        {
            Vector2 uv = chosen.ua * bary.x + chosen.ub * bary.y + chosen.uc * bary.z;
            uv = Vector2.Scale(uv, chosen.scale) + chosen.offset;
            if (chosen.texture.wrapMode == TextureWrapMode.Clamp) uv = new Vector2(Mathf.Clamp01(uv.x), Mathf.Clamp01(uv.y));
            else uv = new Vector2(Mathf.Repeat(uv.x, 1), Mathf.Repeat(uv.y, 1));
            color *= chosen.texture.GetPixelBilinear(uv.x, uv.y);
        }
        return color;
    }
    static string Palette(Color c)
    {
        string[] names = { "Red", "Dark Red", "Yellow", "Green", "Blue", "Cyan", "White", "Black", "Peach", "Orange", "Purple", "Pink" };
        Color[] colors = { new Color32(201, 74, 67, 255), new Color32(120, 53, 47, 255), new Color32(245, 200, 76, 255), new Color32(88, 184, 120, 255), new Color32(76, 145, 216, 255), new Color32(84, 198, 200, 255), new Color32(232, 228, 216, 255), new Color32(56, 56, 61, 255), new Color32(233, 160, 109, 255), new Color32(232, 121, 66, 255), new Color32(145, 107, 208, 255), new Color32(217, 134, 185, 255) };
        int best = 0; float score = float.MaxValue;
        for (int i = 0; i < colors.Length; i++) { float dr = c.r - colors[i].r, dg = c.g - colors[i].g, db = c.b - colors[i].b; float d = dr * dr + dg * dg + db * db; if (d < score) { score = d; best = i; } }
        return names[best];
    }

    static void Preview(LevelData data, float cell)
    {
        var root = new GameObject("VoxelPreview_" + data.levelName);
        var primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
        primitive.transform.SetParent(root.transform, false); primitive.transform.localScale = Vector3.one * cell * 0.94f;
        var palette = new Dictionary<string, Color>{
            {"Red",new Color32(201,74,67,255)},{"Dark Red",new Color32(120,53,47,255)},{"Yellow",new Color32(245,200,76,255)},
            {"Green",new Color32(88,184,120,255)},{"Blue",new Color32(76,145,216,255)},{"Cyan",new Color32(84,198,200,255)},
            {"White",new Color32(232,228,216,255)},{"Black",new Color32(56,56,61,255)},{"Peach",new Color32(233,160,109,255)},
            {"Orange",new Color32(232,121,66,255)},{"Purple",new Color32(145,107,208,255)},{"Pink",new Color32(217,134,185,255)}};
        var mats = new Dictionary<string, Material>();
        foreach (var block in data.blocks)
        {
            var go = Instantiate(primitive, root.transform); go.name = $"Block_{block.x}_{block.y}_{block.z}_{block.colorName}";
            go.transform.localPosition = new Vector3(block.x * cell, block.y * cell, block.z * cell);
            if (!mats.TryGetValue(block.colorName, out Material mat)) { mat = new Material(Shader.Find("Standard")); mat.color = palette[block.colorName]; mats.Add(block.colorName, mat); }
            go.GetComponent<Renderer>().sharedMaterial = mat; DestroyImmediate(go.GetComponent<Collider>());
        }
        DestroyImmediate(primitive); Selection.activeGameObject = root; EditorSceneManager.MarkSceneDirty(root.scene);
    }
}
