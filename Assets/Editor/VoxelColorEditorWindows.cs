// Cube Land Puzzle - 3D Voxel Color Editor for Unity 6.3
// Put this file at Assets/Editor/VoxelColorEditorWindow.cs
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class VoxelColorEditorWindow : EditorWindow
{
    [Serializable]
    private class LevelData
    {
        public string levelName;
        public int sizeX, sizeY, sizeZ;
        public List<BlockData> blocks = new List<BlockData>();
    }
    [Serializable]
    private class BlockData
    {
        public int x, y, z;
        public string colorName;
        public string colorHex;
    }

    private LevelData data;
    private string filePath;
    private string status = "Mở file voxel JSON để bắt đầu.";
    private Color paintColor = new Color(.68f, .20f, .22f, 1);
    private Color sourceColor = Color.white;
    private int selectedIndex = -1;
    private int selectedY;
    private bool paintMode = true;
    private bool showBulk = true;
    private Vector2 scroll;
    private PreviewRenderUtility preview;
    private Rect previewRect;
    private float yaw = 35f, pitch = 22f, zoom = 1f;
    private Vector2 dragStart;
    private bool dragging;
    private readonly Dictionary<string, Color> palette = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
    {
        {"Red",new Color(.68f,.20f,.22f)}, {"Dark Red",new Color(.39f,.12f,.15f)},
        {"Yellow",new Color(.78f,.61f,.25f)}, {"Green",new Color(.25f,.52f,.32f)},
        {"Blue",new Color(.25f,.39f,.66f)}, {"Cyan",new Color(.28f,.59f,.62f)},
        {"White",new Color(.82f,.81f,.76f)}, {"Black",new Color(.18f,.18f,.19f)},
        {"Peach",new Color(.77f,.55f,.44f)}, {"Orange",new Color(.76f,.36f,.21f)},
        {"Purple",new Color(.48f,.32f,.59f)}, {"Pink",new Color(.72f,.35f,.49f)}
    };
    private static readonly string[] names = { "Red", "Dark Red", "Yellow", "Green", "Blue", "Cyan", "White", "Black", "Peach", "Orange", "Purple", "Pink" };

    [MenuItem("Cube Land/Voxel Color Editor")]
    public static void Open() { GetWindow<VoxelColorEditorWindow>("Voxel Color Editor"); }

    private void OnEnable() { EnsurePreview(); }
    private void OnDisable()
    {
        if (preview != null) { preview.Cleanup(); preview = null; }
    }
    private void EnsurePreview()
    {
        if (preview == null) preview = new PreviewRenderUtility();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Cube Land — 3D Voxel Color Editor", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Mở JSON voxel, sau đó click trực tiếp lên khối trong mô hình 3D để tô. Giữ chuột phải và kéo để xoay; cuộn con lăn để zoom. Màu lưu trong colorHex, colorName vẫn tương thích hệ thống cũ.", MessageType.Info);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Mở JSON...", GUILayout.Height(26))) OpenJson();
            GUI.enabled = data != null;
            if (GUILayout.Button("Lưu", GUILayout.Height(26))) SaveJson(false);
            if (GUILayout.Button("Lưu thành...", GUILayout.Height(26))) SaveJson(true);
            GUI.enabled = true;
        }
        if (data == null) { EditorGUILayout.HelpBox(status, MessageType.None); return; }

        EditorGUILayout.LabelField($"{data.levelName}   |   {data.sizeX} × {data.sizeY} × {data.sizeZ}   |   {data.blocks.Count} voxel");
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("Màu tô", GUILayout.Width(48));
            paintColor = EditorGUILayout.ColorField(
                new GUIContent("Màu tô"),
                paintColor,
                true, true, false,
                GUILayout.MinWidth(100)
               );
            if (GUILayout.Button("Tô khối chọn", GUILayout.Width(100))) PaintSelected();
        }
        EditorGUILayout.LabelField("Màu nhanh");
        using (new EditorGUILayout.HorizontalScope())
        {
            for (int i = 0; i < names.Length; i++)
            {
                Color old = GUI.backgroundColor; GUI.backgroundColor = palette[names[i]];
                if (GUILayout.Button(names[i], GUILayout.Height(22))) paintColor = palette[names[i]];
                GUI.backgroundColor = old;
                if (i == 5) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
            }
        }

        Rect r = GUILayoutUtility.GetRect(200, 360, GUILayout.ExpandWidth(true));
        Draw3DPreview(r);
        HandlePreviewInput(r);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Tô toàn bộ model")) { PaintAll(paintColor); Repaint(); }
            if (GUILayout.Button("Tô tầng Y hiện tại")) { PaintLayer(paintColor); Repaint(); }
        }
        showBulk = EditorGUILayout.Foldout(showBulk, "Tô / thay màu hàng loạt", true);
        if (showBulk)
        {
            EditorGUILayout.LabelField("Màu nguồn", GUILayout.Width(75));
            sourceColor = EditorGUILayout.ColorField(
                new GUIContent("Màu nguồn"),
                sourceColor,
                true, true, false,
                GUILayout.MinWidth(100)
            );
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Tô các khối gần màu nguồn")) { PaintMatching(sourceColor, paintColor); Repaint(); }
                if (GUILayout.Button("Đổi màu nguồn → màu tô")) { ReplaceMatching(sourceColor, paintColor); Repaint(); }
            }
        }
        if (selectedIndex >= 0 && selectedIndex < data.blocks.Count)
        {
            BlockData b = data.blocks[selectedIndex];
            EditorGUILayout.LabelField($"Khối chọn: ({b.x}, {b.y}, {b.z}) — {b.colorName} {b.colorHex}");
        }
        EditorGUILayout.HelpBox(status, MessageType.None);
    }

    private void Draw3DPreview(Rect rect)
    {
        previewRect = rect;
        EditorGUI.DrawRect(rect, new Color(.13f, .15f, .19f));
        if (data == null || data.blocks == null || data.blocks.Count == 0)
        {
            GUI.Label(rect, "Không có voxel để hiển thị", EditorStyles.centeredGreyMiniLabel); return;
        }
        EnsurePreview();
        preview.BeginPreview(rect, GUIStyle.none);
        var objects = new List<GameObject>();
        var mats = new Dictionary<string, Material>();
        try
        {
            foreach (BlockData b in data.blocks)
            {
                if (b == null) continue;
                Color c = GetColor(b);
                string key = ColorUtility.ToHtmlStringRGB(c);
                if (!mats.TryGetValue(key, out Material mat))
                {
                    mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                    mat.color = c; mats[key] = mat;
                }
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.hideFlags = HideFlags.HideAndDontSave;
                cube.transform.position = new Vector3(b.x, b.y, b.z);
                cube.transform.localScale = Vector3.one * .96f;
                cube.GetComponent<MeshRenderer>().sharedMaterial = mat;

                // Đưa khối vào cảnh Preview riêng của Unity
                preview.AddSingleGO(cube);

                objects.Add(cube);
            }
            Vector3 center = new Vector3((data.sizeX - 1) / 2f, (data.sizeY - 1) / 2f, (data.sizeZ - 1) / 2f);
            float radius = Mathf.Max(data.sizeX, Mathf.Max(data.sizeY, data.sizeZ)) * 1.35f + 1f;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            preview.camera.transform.position = center + rot * (Vector3.back * radius / Mathf.Max(.35f, zoom));
            preview.camera.transform.rotation = rot;
            preview.camera.nearClipPlane = .01f;
            preview.camera.farClipPlane = 1000f;
            preview.camera.fieldOfView = 35;
            preview.camera.clearFlags = CameraClearFlags.Color;
            preview.camera.backgroundColor = new Color(.13f, .15f, .19f);
            preview.lights[0].intensity = 1.25f;
            preview.lights[0].transform.rotation = Quaternion.Euler(35, 35, 0);
            preview.lights[1].intensity = .7f;
            preview.ambientColor = new Color(.55f, .55f, .55f);
            preview.camera.Render();
            Texture result = preview.EndPreview();
            GUI.DrawTexture(rect, result, ScaleMode.StretchToFill, false);
            if (selectedIndex >= 0 && selectedIndex < data.blocks.Count)
                GUI.Label(new Rect(rect.x + 8, rect.y + 6, rect.width - 16, 20), "Đã chọn voxel — click khối khác để tô | Chuột phải kéo: xoay | Scroll: zoom", EditorStyles.whiteMiniLabel);
        }
        finally
        {
            foreach (GameObject go in objects) DestroyImmediate(go);
            foreach (Material m in mats.Values) DestroyImmediate(m);
        }
    }

    private void HandlePreviewInput(Rect rect)
    {
        Event e = Event.current;
        if (!rect.Contains(e.mousePosition)) return;
        if (e.type == EventType.MouseDown && e.button == 1)
        {
            dragging = true; dragStart = e.mousePosition; e.Use();
        }
        else if (e.type == EventType.MouseDrag && dragging && e.button == 1)
        {
            Vector2 delta = e.mousePosition - dragStart; dragStart = e.mousePosition;
            yaw += delta.x * .8f; pitch = Mathf.Clamp(pitch - delta.y * .6f, -80, 80); Repaint(); e.Use();
        }
        else if (e.type == EventType.MouseUp && e.button == 1) { dragging = false; e.Use(); }
        else if (e.type == EventType.ScrollWheel)
        {
            zoom = Mathf.Clamp(zoom * (1f + e.delta.y * .04f), .35f, 3.5f); Repaint(); e.Use();
        }
        else if (e.type == EventType.MouseDown && e.button == 0)
        {
            int hit = HitTestVoxel(e.mousePosition, rect);
            if (hit >= 0)
            {
                selectedIndex = hit;
                if (paintMode) { SetColor(data.blocks[hit], paintColor); status = $"Đã tô voxel ({data.blocks[hit].x}, {data.blocks[hit].y}, {data.blocks[hit].z}). Bấm Lưu để ghi JSON."; }
                else status = "Đã chọn voxel.";
                Repaint(); e.Use();
            }
        }
    }

    private int HitTestVoxel(Vector2 mouse, Rect rect)
    {
        if (data == null || data.blocks == null || data.blocks.Count == 0) return -1;
        EnsurePreview();
        Vector3 center = new Vector3((data.sizeX - 1) / 2f, (data.sizeY - 1) / 2f, (data.sizeZ - 1) / 2f);
        float radius = Mathf.Max(data.sizeX, Mathf.Max(data.sizeY, data.sizeZ)) * 1.35f + 1f;
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
        preview.camera.transform.position = center + rot * (Vector3.back * radius / Mathf.Max(.35f, zoom));
        preview.camera.transform.rotation = rot;
        preview.camera.nearClipPlane = .01f; preview.camera.farClipPlane = 1000; preview.camera.fieldOfView = 35;
        preview.camera.pixelRect = new Rect(0, 0, Mathf.Max(1, rect.width), Mathf.Max(1, rect.height));
        float px = mouse.x - rect.x;
        float py = rect.height - (mouse.y - rect.y);
        Ray ray = preview.camera.ScreenPointToRay(new Vector3(px, py, 0));
        float nearest = float.MaxValue; int found = -1;
        for (int i = 0; i < data.blocks.Count; i++)
        {
            BlockData b = data.blocks[i]; if (b == null) continue;
            Bounds bounds = new Bounds(new Vector3(b.x, b.y, b.z), Vector3.one * .96f);
            if (bounds.IntersectRay(ray, out float distance) && distance < nearest) { nearest = distance; found = i; }
        }
        return found;
    }

    private void OpenJson()
    {
        string path = EditorUtility.OpenFilePanel("Mở Voxel JSON", Application.dataPath, "json");
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            LevelData loaded = JsonUtility.FromJson<LevelData>(File.ReadAllText(path));
            if (loaded == null || loaded.blocks == null || loaded.sizeX <= 0 || loaded.sizeY <= 0 || loaded.sizeZ <= 0)
            { status = "JSON không đúng định dạng voxel: cần levelName, sizeX/Y/Z, blocks."; return; }
            data = loaded; filePath = path; selectedIndex = -1;
            status = "Đã mở " + path; Repaint();
        }
        catch (Exception ex) { status = "Lỗi đọc JSON: " + ex.Message; Debug.LogException(ex); }
    }

    private void SaveJson(bool saveAs)
    {
        if (data == null) return;
        string path = filePath;
        if (saveAs || string.IsNullOrEmpty(path))
            path = EditorUtility.SaveFilePanel("Lưu Voxel JSON", Path.Combine(Application.dataPath, "Resources/Levels"), (data.levelName ?? "Voxel_Level") + ".json", "json");
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            foreach (BlockData b in data.blocks) if (b != null) { Color c = GetColor(b); b.colorHex = ToHex(c); b.colorName = ClosestName(c); }
            File.WriteAllText(path, JsonUtility.ToJson(data, true));
            filePath = path;
            if (path.Replace('\\', '/').StartsWith(Application.dataPath.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase)) AssetDatabase.Refresh();
            status = "Đã lưu JSON: " + path;
        }
        catch (Exception ex) { status = "Lỗi lưu: " + ex.Message; Debug.LogException(ex); }
    }

    private void PaintSelected()
    {
        if (data == null || selectedIndex < 0 || selectedIndex >= data.blocks.Count) { status = "Hãy click chọn một voxel trong preview 3D trước."; return; }
        SetColor(data.blocks[selectedIndex], paintColor); status = "Đã đổi màu khối chọn. Bấm Lưu để ghi JSON.";
    }
    private void PaintAll(Color c) { foreach (BlockData b in data.blocks) if (b != null) SetColor(b, c); status = "Đã tô toàn bộ model."; }
    private void PaintLayer(Color c) { foreach (BlockData b in data.blocks) if (b != null && b.y == selectedY) SetColor(b, c); status = "Đã tô tầng Y=" + selectedY + "."; }
    private void PaintMatching(Color source, Color target) { foreach (BlockData b in data.blocks) if (b != null && Dist(GetColor(b), source) < .015f) SetColor(b, target); status = "Đã tô các voxel gần màu nguồn."; }
    private void ReplaceMatching(Color source, Color target) { PaintMatching(source, target); status = "Đã thay màu nguồn bằng màu tô."; }
    private Color GetColor(BlockData b)
    {
        if (b != null && !string.IsNullOrEmpty(b.colorHex) && ColorUtility.TryParseHtmlString(b.colorHex, out Color c)) return c;
        return b != null && b.colorName != null && palette.TryGetValue(b.colorName, out Color named) ? named : Color.white;
    }
    private void SetColor(BlockData b, Color c) { b.colorHex = ToHex(c); b.colorName = ClosestName(c); }
    private string ToHex(Color c) { return "#" + ColorUtility.ToHtmlStringRGB(c); }
    private string ClosestName(Color c)
    {
        string best = "Red"; float bestD = float.MaxValue;
        foreach (var kv in palette) { float d = Dist(c, kv.Value); if (d < bestD) { bestD = d; best = kv.Key; } }
        return best;
    }
    private float Dist(Color a, Color b) { float r = a.r - b.r, g = a.g - b.g, bl = a.b - b.b; return r * r + g * g + bl * bl; }
}
