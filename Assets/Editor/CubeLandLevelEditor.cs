using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

[Serializable]
public class CubeLandLevelData
{
    public string levelName = "Level_01";
    public int difficulty = 1;
    public List<CubeLandStackData> stacks = new List<CubeLandStackData>();
}
[Serializable]
public class CubeLandStackData
{
    public string stackName = "Stack 1";
    public List<CubeLandShellData> shells = new List<CubeLandShellData>();
}
[Serializable]
public class CubeLandShellData
{
    public string colorName = "Red";
    public int count = 10;
}

// Dinh dang model voxel JSON duoc tao boi Voxel Editor.
[Serializable]
public class CubeLandVoxelModelData
{
    public string levelName;
    public int sizeX;
    public int sizeY;
    public int sizeZ;
    public List<CubeLandVoxelModelBlock> blocks = new List<CubeLandVoxelModelBlock>();
}

[Serializable]
public class CubeLandVoxelModelBlock
{
    public int x;
    public int y;
    public int z;
    public string colorName;
}

public class CubeLandLevelEditor : EditorWindow
{
    private CubeLandLevelData data = new CubeLandLevelData();
    private Vector2 leftScroll;
    private float rotationX = 22f, rotationY = -35f, zoom = 1f;
    private bool dragging;
    private Vector2 lastMousePosition;
    private string status = "Tao level moi.";
    private PreviewRenderUtility previewUtility;
    private Mesh cubeMesh;
    private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    private CubeLandVoxelModelData referenceModel;
    private string referenceModelPath = "";
    private Vector2 layerInfoScroll;
    private Vector2 stackCellsScroll;
    private bool showReferenceModel = true;
    private int onlyShellDepth = -1;
    private Dictionary<Vector3Int, int> voxelShellDepths = new Dictionary<Vector3Int, int>();
    private bool paintMode = false; // Default to rotate mode so opening the editor never traps left-drag in paint mode.

    private readonly string[] colorNames = {
        "Red", "Dark Red", "Yellow", "Green", "Blue", "Cyan",
        "White", "Black", "Peach", "Orange", "Purple", "Pink"
    };
    // Palette can giua: giam do choi, tang do tach biet giua cac mau gan nhau.
    // Peach duoc chuyen sang mau da/terracotta dam hon de khong bi chim tren nen sang.
    private readonly Color[] colors = {
        new Color(.78f,.075f,.085f),  // Red
        new Color(.38f,.035f,.055f),  // Dark Red
        new Color(.88f,.66f,.075f),   // Yellow
        new Color(.10f,.52f,.20f),    // Green
        new Color(.075f,.29f,.72f),   // Blue
        new Color(.035f,.55f,.60f),   // Cyan
        new Color(.82f,.84f,.82f),    // White
        new Color(.075f,.08f,.095f),  // Black
        new Color(.76f,.43f,.30f),    // Peach / warm terracotta
        new Color(.86f,.29f,.055f),   // Orange
        new Color(.47f,.13f,.66f),    // Purple
        new Color(.76f,.19f,.39f)     // Pink
    };

    [MenuItem("Tools/Cube Land/Level Editor")]
    public static void OpenWindow()
    {
        CubeLandLevelEditor w = GetWindow<CubeLandLevelEditor>("Cube Land Editor");
        w.minSize = new Vector2(1100, 650);
        w.Show();
    }

    private void OnEnable()
    {
        if (data == null) data = new CubeLandLevelData();
        if (data.stacks == null) data.stacks = new List<CubeLandStackData>();
        if (data.stacks.Count == 0) AddStack();
        InitPreview();
    }

    private void OnDisable()
    {
        if (previewUtility != null) { previewUtility.Cleanup(); previewUtility = null; }
        foreach (Material m in materials.Values) if (m != null) DestroyImmediate(m);
        materials.Clear();
        if (cubeMesh != null) { DestroyImmediate(cubeMesh); cubeMesh = null; }
    }

    private void InitPreview()
    {
        if (previewUtility == null)
        {
            previewUtility = new PreviewRenderUtility();
            previewUtility.cameraFieldOfView = 30f;
            previewUtility.camera.clearFlags = CameraClearFlags.Color;
            previewUtility.camera.backgroundColor = new Color(.12f, .15f, .21f);
            previewUtility.lights[0].intensity = 1.25f;
            previewUtility.lights[0].transform.rotation = Quaternion.Euler(35f, 35f, 0f);
            previewUtility.lights[1].intensity = 0.45f;
            previewUtility.ambientColor = new Color(.20f, .20f, .22f);
        }
        if (cubeMesh == null)
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubeMesh = Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
            cubeMesh.name = "CubeLandPreviewMesh";
            DestroyImmediate(temp);
        }
    }

    private void OnGUI()
    {
        InitPreview();
        EditorGUILayout.BeginHorizontal();

        // LEFT: controls, model layer statistics, stacks and palette.
        EditorGUILayout.BeginVertical(GUILayout.Width(Mathf.Clamp(position.width * 0.37f, 440f, 570f)));
        leftScroll = EditorGUILayout.BeginScrollView(leftScroll, false, true);
        DrawToolbar();
        EditorGUILayout.Space(4);
        if (referenceModel != null) DrawModelLayerPanel();
        EditorGUILayout.Space(4);
        DrawStacksPanel();
        EditorGUILayout.Space(4);
        if (referenceModel != null) DrawColorBalancePanel();
        EditorGUILayout.Space(4);
        DrawColorPalette();
        EditorGUILayout.Space(4);
        EditorGUILayout.HelpBox(status, MessageType.Info);
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();

        // RIGHT: large persistent 3D model preview.
        DrawPreviewPanel();
        EditorGUILayout.EndHorizontal();

        if (GUI.changed) Repaint();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("CUBE LAND - LEVEL EDITOR", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(data.stacks.Count >= 5))
        {
            if (GUILayout.Button(data.stacks.Count >= 5 ? "Da du 5 Stack" : "+ Stack", GUILayout.Width(110), GUILayout.Height(24)))
                AddStack();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        data.levelName = EditorGUILayout.TextField("Level", data.levelName);
        data.difficulty = EditorGUILayout.IntSlider("Do kho", data.difficulty, 1, 10);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Moi", GUILayout.Height(24))) CreateNewLevel();
        if (GUILayout.Button("Luu", GUILayout.Height(24))) SaveLevel();
        if (GUILayout.Button("Mo", GUILayout.Height(24))) LoadLevel();
        if (GUILayout.Button("Tai model", GUILayout.Height(24))) LoadReferenceModel();
        if (referenceModel != null && GUILayout.Button("Bo model", GUILayout.Width(75)))
        {
            referenceModel = null;
            referenceModelPath = "";
            status = "Da bo model tham chieu.";
        }
        int total = 0;
        foreach (var st in data.stacks)
            if (st != null && st.shells != null)
                foreach (var sh in st.shells) if (sh != null) total += Mathf.Max(0, sh.count);
        EditorGUILayout.LabelField($"Stack: {data.stacks.Count} | Cell: {total}");
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }


    private void DrawModelLayerPanel()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("MODEL THAM CHIEU - THONG KE THEO LOP", EditorStyles.boldLabel);
        showReferenceModel = GUILayout.Toggle(showReferenceModel, "Xem model goc", "Button", GUILayout.Width(105));
        if (GUILayout.Button("Luu mau model", GUILayout.Width(105))) SaveReferenceModel();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();
        // Explicit mutually-exclusive tools: Rotate is the default; Paint only paints on click.
        Color oldToolColor = GUI.backgroundColor;
        GUI.backgroundColor = !paintMode ? new Color(0.25f, 0.55f, 0.85f) : oldToolColor;
        if (GUILayout.Button("Xoay model", "Button", GUILayout.Width(105)))
        {
            paintMode = false;
            dragging = false;
            status = "Dang o che do Xoay model. Giu chuot trai va keo de xoay.";
        }
        GUI.backgroundColor = paintMode ? new Color(0.25f, 0.65f, 0.35f) : oldToolColor;
        if (GUILayout.Button("To voxel", "Button", GUILayout.Width(105)))
        {
            paintMode = true;
            dragging = false;
            status = "Dang o che do To voxel. Chon mau, sau do click voxel trong lop Only.";
        }
        GUI.backgroundColor = oldToolColor;
        if (GUILayout.Button("Hien tat ca lop", GUILayout.Width(115))) onlyShellDepth = -1;
        EditorGUILayout.LabelField(onlyShellDepth >= 0 ? "Dang Only lop vo " + (onlyShellDepth + 1) : "Dang hien tat ca lop");
        EditorGUILayout.EndHorizontal();

        int totalBlocks = referenceModel.blocks != null ? referenceModel.blocks.Count : 0;
        voxelShellDepths = BuildVoxelShellDepths();
        EditorGUILayout.LabelField($"Model: {Path.GetFileName(referenceModelPath)} | Kich thuoc: {referenceModel.sizeX} x {referenceModel.sizeY} x {referenceModel.sizeZ} | So lop vo: {CountOccupiedLayers()} | Tong block: {totalBlocks}");
        if (referenceModel.blocks == null || referenceModel.blocks.Count == 0)
        {
            EditorGUILayout.HelpBox("Model khong co block nao.", MessageType.Warning);
            EditorGUILayout.EndVertical();
            return;
        }

        SortedDictionary<int, Dictionary<string, int>> layerCounts = new SortedDictionary<int, Dictionary<string, int>>();
        foreach (CubeLandVoxelModelBlock block in referenceModel.blocks)
        {
            if (block == null) continue;
            int depth;
            if (!voxelShellDepths.TryGetValue(new Vector3Int(block.x, block.y, block.z), out depth)) continue;
            if (!layerCounts.ContainsKey(depth))
                layerCounts[depth] = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            string color = string.IsNullOrWhiteSpace(block.colorName) ? "Unknown" : block.colorName;
            if (!layerCounts[depth].ContainsKey(color)) layerCounts[depth][color] = 0;
            layerCounts[depth][color]++;
        }

        layerInfoScroll = EditorGUILayout.BeginScrollView(layerInfoScroll, GUILayout.Height(Mathf.Min(190, 28 + layerCounts.Count * 27)));
        foreach (KeyValuePair<int, Dictionary<string, int>> layer in layerCounts)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Lop vo " + (layer.Key + 1), EditorStyles.boldLabel, GUILayout.Width(85));
            EditorGUILayout.LabelField("Tong: " + SumColorCounts(layer.Value), GUILayout.Width(65));
            bool isOnly = onlyShellDepth == layer.Key;
            Color oldOnly = GUI.backgroundColor;
            if (isOnly) GUI.backgroundColor = new Color(.25f, .65f, .35f);
            if (GUILayout.Button(isOnly ? "Only ✓" : "Only", GUILayout.Width(55), GUILayout.Height(22)))
            {
                onlyShellDepth = isOnly ? -1 : layer.Key;
                showReferenceModel = true;
                status = onlyShellDepth >= 0 ? "Chi hien thi lop vo " + (onlyShellDepth + 1) + ". Chon mau va click voxel de to." : "Da hien lai tat ca cac lop vo.";
            }
            GUI.backgroundColor = oldOnly;
            foreach (KeyValuePair<string, int> color in layer.Value)
            {
                int ci = Array.IndexOf(colorNames, color.Key);
                Color old = GUI.backgroundColor;
                if (ci >= 0) GUI.backgroundColor = colors[ci];
                if (GUILayout.Button(color.Key + " x" + color.Value, GUILayout.MinWidth(70), GUILayout.Height(22)))
                {
                    if (ci >= 0) selectedColorIndex = ci;
                    status = "Lop vo " + (layer.Key + 1) + ": da chon mau " + color.Key + " (" + color.Value + " block).";
                }
                GUI.backgroundColor = old;
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.HelpBox("Lop vo duoc tinh bang cach boc dan cac voxel tu ben ngoai vao trong (khong phai mat phang X/Y/Z). Bam Only de xem mot lop vo, chon mau roi click voxel de to.", MessageType.Info);
        EditorGUILayout.EndVertical();
    }

    private int CountOccupiedLayers()
    {
        if (referenceModel == null || referenceModel.blocks == null) return 0;
        if (voxelShellDepths == null || voxelShellDepths.Count == 0) voxelShellDepths = BuildVoxelShellDepths();
        HashSet<int> depths = new HashSet<int>(voxelShellDepths.Values);
        return depths.Count;
    }

    // Peel the occupied voxel volume from its exterior inward. Depth 0 is the outer shell,
    // depth 1 is the next inner shell, etc. This is intentionally NOT a horizontal Y slice.
    private Dictionary<Vector3Int, int> BuildVoxelShellDepths()
    {
        Dictionary<Vector3Int, int> result = new Dictionary<Vector3Int, int>();
        if (referenceModel == null || referenceModel.blocks == null) return result;
        HashSet<Vector3Int> remaining = new HashSet<Vector3Int>();
        foreach (CubeLandVoxelModelBlock b in referenceModel.blocks)
            if (b != null) remaining.Add(new Vector3Int(b.x, b.y, b.z));

        Vector3Int[] dirs = {
            Vector3Int.right, Vector3Int.left, Vector3Int.up,
            Vector3Int.down, new Vector3Int(0,0,1), new Vector3Int(0,0,-1)
        };
        int depth = 0;
        while (remaining.Count > 0)
        {
            List<Vector3Int> boundary = new List<Vector3Int>();
            foreach (Vector3Int p in remaining)
            {
                for (int i = 0; i < dirs.Length; i++)
                {
                    if (!remaining.Contains(p + dirs[i])) { boundary.Add(p); break; }
                }
            }
            // A finite voxel set always has a boundary; guard against malformed duplicate data.
            if (boundary.Count == 0) boundary.AddRange(remaining);
            foreach (Vector3Int p in boundary) { result[p] = depth; remaining.Remove(p); }
            depth++;
        }
        return result;
    }

    private int SumColorCounts(Dictionary<string, int> counts)
    {
        int total = 0;
        foreach (int value in counts.Values) total += value;
        return total;
    }

    private void LoadReferenceModel()
    {
        string path = EditorUtility.OpenFilePanel("Chon model voxel JSON", "", "json");
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            CubeLandVoxelModelData loaded = JsonUtility.FromJson<CubeLandVoxelModelData>(File.ReadAllText(path));
            if (loaded == null || loaded.blocks == null || loaded.blocks.Count == 0)
            {
                EditorUtility.DisplayDialog("Khong doc duoc model", "File JSON can co sizeX, sizeY, sizeZ va mang blocks voi x, y, z, colorName.", "Dong");
                return;
            }
            referenceModel = loaded;
            referenceModelPath = path;
            showReferenceModel = true;
            status = "Da tai model tham chieu va thong ke mau theo tung lop.";
            Repaint();
        }
        catch (Exception ex)
        {
            status = "Loi tai model: " + ex.Message;
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Loi tai model", ex.Message, "Dong");
        }
    }

    private void SaveReferenceModel()
    {
        if (referenceModel == null || referenceModel.blocks == null) return;
        string path = EditorUtility.SaveFilePanel("Luu model voxel da chinh mau", Path.GetDirectoryName(referenceModelPath),
            Path.GetFileNameWithoutExtension(referenceModelPath) + "_edited", "json");
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            File.WriteAllText(path, JsonUtility.ToJson(referenceModel, true));
            referenceModelPath = path;
            status = "Da luu model va mau voxel: " + path;
            if (path.StartsWith(Application.dataPath)) AssetDatabase.Refresh();
        }
        catch (Exception ex) { status = "Loi luu model: " + ex.Message; Debug.LogException(ex); }
    }

    private void DrawStacksPanel()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("STACK  (Batch dau cot la TOP)", EditorStyles.boldLabel);

        // Fixed-height stack area: five equal-width cards, vertical scrolling only.
        float leftWidth = Mathf.Clamp(position.width * 0.37f, 440f, 570f);
        float cardWidth = Mathf.Max(70f, (leftWidth - 34f) / 5f);
        const float stackAreaHeight = 250f;

        stackCellsScroll = EditorGUILayout.BeginScrollView(
            stackCellsScroll, false, true, GUILayout.Height(stackAreaHeight));

        EditorGUILayout.BeginHorizontal();
        for (int i = 0; i < 5; i++)
        {
            if (i < data.stacks.Count)
                DrawStackCard(i, cardWidth);
            else
            {
                using (new EditorGUI.DisabledScope(data.stacks.Count >= 5))
                {
                    if (GUILayout.Button("+ Stack", GUILayout.Width(cardWidth), GUILayout.Height(64f)))
                        AddStack();
                }
            }
            if (i < 4) GUILayout.Space(3f);
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }


    // Compare the reference model's color totals with the total counts entered
    // across every Cell in every Stack. Positive delta means excess Cells;
    // negative delta means missing Cells.
    private void DrawColorBalancePanel()
    {
        if (referenceModel == null || referenceModel.blocks == null) return;

        Dictionary<string, int> modelCounts =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, int> cellCounts =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (CubeLandVoxelModelBlock block in referenceModel.blocks)
        {
            if (block == null) continue;
            string color = NormalizeColorName(block.colorName);
            if (!modelCounts.ContainsKey(color)) modelCounts[color] = 0;
            modelCounts[color]++;
        }

        int totalCells = 0;
        if (data != null && data.stacks != null)
        {
            foreach (CubeLandStackData stack in data.stacks)
            {
                if (stack == null || stack.shells == null) continue;
                foreach (CubeLandShellData shell in stack.shells)
                {
                    if (shell == null) continue;
                    string color = NormalizeColorName(shell.colorName);
                    int count = Mathf.Max(0, shell.count);
                    if (!cellCounts.ContainsKey(color)) cellCounts[color] = 0;
                    cellCounts[color] += count;
                    totalCells += count;
                }
            }
        }

        List<string> orderedColors = new List<string>();
        for (int i = 0; i < colorNames.Length; i++)
        {
            if (modelCounts.ContainsKey(colorNames[i]) ||
                cellCounts.ContainsKey(colorNames[i]))
                orderedColors.Add(colorNames[i]);
        }

        HashSet<string> extraColors = new HashSet<string>(modelCounts.Keys,
            StringComparer.OrdinalIgnoreCase);
        extraColors.UnionWith(cellCounts.Keys);
        foreach (string color in extraColors)
        {
            bool known = false;
            for (int i = 0; i < colorNames.Length; i++)
                if (string.Equals(colorNames[i], color, StringComparison.OrdinalIgnoreCase))
                { known = true; break; }
            if (!known) orderedColors.Add(color);
        }

        int totalModel = referenceModel.blocks.Count;
        int totalDelta = totalCells - totalModel;
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("DOI CHIEU TONG MAU: MODEL vs CELL", EditorStyles.boldLabel);
        EditorGUILayout.LabelField(
            "Model: " + totalModel + " voxel   |   Cell: " + totalCells +
            "   |   Chenh lech: " + (totalDelta > 0 ? "+" : "") + totalDelta,
            EditorStyles.boldLabel);

        if (orderedColors.Count == 0)
        {
            EditorGUILayout.HelpBox("Chua co du lieu mau de doi chieu.", MessageType.Info);
        }
        else
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Mau", EditorStyles.miniBoldLabel, GUILayout.Width(90));
            GUILayout.Label("Model", EditorStyles.miniBoldLabel, GUILayout.Width(65));
            GUILayout.Label("Cell", EditorStyles.miniBoldLabel, GUILayout.Width(65));
            GUILayout.Label("Lech (Cell - Model)", EditorStyles.miniBoldLabel);
            EditorGUILayout.EndHorizontal();

            foreach (string color in orderedColors)
            {
                int model = modelCounts.ContainsKey(color) ? modelCounts[color] : 0;
                int cells = cellCounts.ContainsKey(color) ? cellCounts[color] : 0;
                int delta = cells - model;

                EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
                int colorIndex = Array.FindIndex(colorNames,
                    c => string.Equals(c, color, StringComparison.OrdinalIgnoreCase));
                Color previous = GUI.backgroundColor;
                if (colorIndex >= 0) GUI.backgroundColor = colors[colorIndex];
                GUILayout.Button(color, GUILayout.Width(90), GUILayout.Height(21));
                GUI.backgroundColor = previous;

                GUILayout.Label(model.ToString(), GUILayout.Width(65));
                GUILayout.Label(cells.ToString(), GUILayout.Width(65));

                string deltaText = delta > 0 ? "+" + delta : delta.ToString();
                if (delta == 0)
                    GUILayout.Label("Khớp", EditorStyles.boldLabel);
                else if (delta < 0)
                    GUILayout.Label("Thiếu " + (-delta) + "  (" + deltaText + ")");
                else
                    GUILayout.Label("Thừa " + delta + "  (" + deltaText + ")");
                EditorGUILayout.EndHorizontal();
            }
        }

        if (totalDelta == 0)
            EditorGUILayout.HelpBox("Tong so Cell da bang tong voxel model. Hay kiem tra tiep tung mau de dam bao phan bo mau cung khop.", MessageType.Info);
        else if (totalDelta < 0)
            EditorGUILayout.HelpBox("Level dang thieu tong " + (-totalDelta) + " Cell so voi model.", MessageType.Warning);
        else
            EditorGUILayout.HelpBox("Level dang thua tong " + totalDelta + " Cell so voi model.", MessageType.Warning);

        EditorGUILayout.EndVertical();
    }

    private string NormalizeColorName(string colorName)
    {
        return string.IsNullOrWhiteSpace(colorName) ? "Unknown" : colorName.Trim();
    }

    private void DrawStackCard(int index, float cardWidth)
    {
        CubeLandStackData stack = data.stacks[index];
        if (stack == null) return;
        if (stack.shells == null) stack.shells = new List<CubeLandShellData>();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(cardWidth));
        EditorGUILayout.BeginHorizontal();
        GUIStyle nameStyle = new GUIStyle(EditorStyles.textField)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleCenter
        };
        stack.stackName = EditorGUILayout.TextField(stack.stackName, nameStyle, GUILayout.Height(23f), GUILayout.MinWidth(20));
        if (GUILayout.Button("×", GUILayout.Width(18f), GUILayout.Height(23f)))
        {
            if (data.stacks.Count > 1 && EditorUtility.DisplayDialog("Xoa Stack", "Xoa Stack nay?", "Xoa", "Huy"))
            {
                data.stacks.RemoveAt(index);
                GUIUtility.ExitGUI();
            }
        }
        EditorGUILayout.EndHorizontal();

        // Fixed-size color cells; the count remains editable without changing tile dimensions.
        for (int shellIndex = 0; shellIndex < stack.shells.Count; shellIndex++)
        {
            CubeLandShellData shell = stack.shells[shellIndex];
            if (shell == null) continue;
            int colorIndex = Array.IndexOf(colorNames, shell.colorName);
            if (colorIndex < 0) colorIndex = 0;

            Color oldColor = GUI.backgroundColor;
            GUI.backgroundColor = colors[colorIndex];
            GUIStyle tileStyle = new GUIStyle(GUI.skin.button)
            {
                fixedHeight = 58f,
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            if (GUILayout.Button(shell.count + "\n" + shell.colorName, tileStyle, GUILayout.Width(cardWidth - 8f), GUILayout.Height(58f)))
            {
                selectedColorIndex = colorIndex;
                selectedStackIndex = index;
                selectedShellIndex = shellIndex;
                status = $"Da chon Cell {shell.colorName} trong {stack.stackName}.";
            }
            GUI.backgroundColor = oldColor;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("So luong", GUILayout.Width(48f));
            EditorGUI.BeginChangeCheck();
            int newCount = EditorGUILayout.IntField(shell.count, GUILayout.MinWidth(20f));
            if (EditorGUI.EndChangeCheck())
            {
                shell.count = Mathf.Clamp(newCount, 1, 9999);
                status = "Da cap nhat so luong Cell: " + shell.colorName + " x" + shell.count;
            }
            if (GUILayout.Button("×", GUILayout.Width(18f), GUILayout.Height(18f)))
            {
                stack.shells.RemoveAt(shellIndex);
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(3f);
        }

        if (GUILayout.Button("+", GUILayout.Height(28f), GUILayout.Width(cardWidth - 8f)))
        {
            AddShell(stack, colorNames[selectedColorIndex], 1);
            selectedStackIndex = index;
            selectedShellIndex = stack.shells.Count - 1;
            GUI.changed = true;
        }
        EditorGUILayout.EndVertical();
    }

    private int selectedColorIndex = 0;
    private int selectedStackIndex = -1;
    private int selectedShellIndex = -1;

    private void DrawColorPalette()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("BANG MAU - Chon mau, sau do bam + trong Stack de them Cell", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        for (int i = 0; i < colorNames.Length; i++)
        {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = colors[i];
            GUIStyle buttonStyle = new GUIStyle(GUI.skin.button);
            buttonStyle.fixedWidth = 30;
            buttonStyle.fixedHeight = 27;
            if (GUILayout.Button(selectedColorIndex == i ? "✓" : "", buttonStyle))
            {
                selectedColorIndex = i;
                selectedStackIndex = -1;
                selectedShellIndex = -1;
                status = "Da chon mau: " + colorNames[i] + ". Bam + trong Stack de them Cell.";
            }
            GUI.backgroundColor = previous;
        }
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.LabelField("Mau dang chon: " + colorNames[selectedColorIndex]);
        EditorGUILayout.EndVertical();
    }

    private void DrawPreviewPanel()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        EditorGUILayout.LabelField("MODEL 3D - PREVIEW", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        zoom = EditorGUILayout.Slider("Zoom", zoom, .4f, 2.5f);
        if (GUILayout.Button("Reset", GUILayout.Width(55)))
        { rotationX = 22f; rotationY = -35f; zoom = 1f; }
        EditorGUILayout.EndHorizontal();
        Rect r = GUILayoutUtility.GetRect(300, 300, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        HandlePreviewInput(r);
        DrawReal3DPreview(r);
        EditorGUILayout.HelpBox(paintMode
            ? "Che do TO: click voxel de doi mau. Chon Xoay model de xoay Preview."
            : "Che do XOAY: giu chuot trai va keo de xoay. Dung con lan chuot de zoom.", MessageType.None);
        EditorGUILayout.EndVertical();
    }

    private void HandlePreviewInput(Rect r)
    {
        Event e = Event.current;
        if (!r.Contains(e.mousePosition)) return;
        if (e.type == EventType.MouseDown && e.button == 0)
        {
            if (paintMode)
            {
                // Paint mode is click-only. It must never start a drag/rotation gesture.
                if (referenceModel != null && showReferenceModel && onlyShellDepth >= 0)
                {
                    if (TryPaintReferenceVoxel(r, e.mousePosition))
                        status = "Da to voxel. Bam Luu mau model de luu thay doi.";
                    else
                        status = "Khong trung voxel cua lop Only. Hay click vao voxel dang hien thi.";
                }
                else
                {
                    status = "Muon to mau, hay tai model va chon Only mot lop truoc.";
                }
                e.Use();
                Repaint();
                return;
            }

            // Rotate mode: left mouse drag rotates the preview normally.
            dragging = true;
            lastMousePosition = e.mousePosition;
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && dragging)
        {
            Vector2 d = e.mousePosition - lastMousePosition;
            rotationY += d.x * .8f;
            rotationX = Mathf.Clamp(rotationX - d.y * .8f, -80f, 80f);
            lastMousePosition = e.mousePosition; Repaint(); e.Use();
        }
        else if (e.type == EventType.MouseUp && e.button == 0) dragging = false;
        else if (e.type == EventType.ScrollWheel)
        { zoom = Mathf.Clamp(zoom * (1f - e.delta.y * .04f), .4f, 2.5f); Repaint(); e.Use(); }
    }

    private int GetVoxelShellDepth(CubeLandVoxelModelBlock block)
    {
        if (block == null) return -1;
        int depth;
        return voxelShellDepths.TryGetValue(new Vector3Int(block.x, block.y, block.z), out depth) ? depth : -1;
    }

    private bool TryPaintReferenceVoxel(Rect rect, Vector2 mousePosition)
    {
        if (referenceModel == null || referenceModel.blocks == null || previewUtility == null) return false;
        float vx = Mathf.Clamp01((mousePosition.x - rect.x) / rect.width);
        float vy = Mathf.Clamp01(1f - (mousePosition.y - rect.y) / rect.height);
        Ray ray = previewUtility.camera.ViewportPointToRay(new Vector3(vx, vy, 0f));
        CubeLandVoxelModelBlock best = null;
        float bestDistance = float.MaxValue;
        foreach (CubeLandVoxelModelBlock block in referenceModel.blocks)
        {
            if (block == null || GetVoxelShellDepth(block) != onlyShellDepth) continue;
            Vector3 center = new Vector3(
                block.x - (Mathf.Max(1, referenceModel.sizeX) - 1) * .5f,
                block.y - (Mathf.Max(1, referenceModel.sizeY) - 1) * .5f,
                block.z - (Mathf.Max(1, referenceModel.sizeZ) - 1) * .5f) * .52f;
            Bounds voxelBounds = new Bounds(center, Vector3.one * .49f);
            if (voxelBounds.IntersectRay(ray, out float distance) && distance < bestDistance)
            { bestDistance = distance; best = block; }
        }
        if (best == null) return false;
        best.colorName = colorNames[selectedColorIndex];
        status = "Da to voxel (" + best.x + ", " + best.y + ", " + best.z + ") thanh " + best.colorName + ". Nhan Luu mau model de ghi JSON.";
        return true;
    }

    private void DrawReal3DPreview(Rect rect)
    {
        EditorGUI.DrawRect(rect, new Color(.12f, .15f, .21f));
        // Hien thi toan bo block, khong cat model tai 700 block.
        List<VoxelBlock> blocks = (referenceModel != null && showReferenceModel)
            ? BuildReferenceModelPreviewBlocks(int.MaxValue)
            : BuildPreviewBlocks(int.MaxValue);
        if (blocks.Count == 0)
        {
            GUI.Label(rect, "Them shell de xem mo hinh 3D", CenteredLabelStyle());
            return;
        }

        Bounds bounds = new Bounds(blocks[0].position, Vector3.one);
        foreach (VoxelBlock b in blocks) bounds.Encapsulate(b.position);
        bounds.Expand(1f);
        float maxSize = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, 1f);
        float distance = maxSize * 2.4f / zoom;
        Quaternion orbit = Quaternion.Euler(rotationX, rotationY, 0f);
        Vector3 direction = orbit * Vector3.back;
        previewUtility.camera.transform.position = bounds.center - direction * distance;
        previewUtility.camera.transform.rotation = Quaternion.LookRotation(
            bounds.center - previewUtility.camera.transform.position, Vector3.up);
        previewUtility.camera.nearClipPlane = .01f;
        previewUtility.camera.farClipPlane = distance + maxSize * 5f;
        previewUtility.camera.aspect = Mathf.Max(.1f, rect.width / Mathf.Max(1f, rect.height));

        foreach (VoxelBlock b in blocks)
        {
            Material mat = GetMaterial(b.colorName);
            Matrix4x4 matrix = Matrix4x4.TRS(b.position, Quaternion.identity, Vector3.one * .48f);
            previewUtility.DrawMesh(cubeMesh, matrix, mat, 0);
        }

        previewUtility.BeginPreview(rect, GUIStyle.none);
        previewUtility.camera.Render();
        Texture image = previewUtility.EndPreview();
        GUI.DrawTexture(rect, image, ScaleMode.StretchToFill, false);
        GUI.Label(new Rect(rect.x + 8, rect.y + 6, rect.width - 16, 22),
            (referenceModel != null && showReferenceModel ? "Model goc" : "Stack hien tai") + $" | Hien thi {blocks.Count} khoi", EditorStyles.whiteLabel);
    }

    private Material GetMaterial(string colorName)
    {
        if (materials.TryGetValue(colorName, out Material cached) && cached != null) return cached;
        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        Material m = new Material(shader) { name = "CubeLandPreview_" + colorName };
        Color c = GetColor(colorName);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", .04f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .04f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        materials[colorName] = m;
        return m;
    }

    private GUIStyle CenteredLabelStyle()
    {
        GUIStyle s = new GUIStyle(EditorStyles.whiteLabel);
        s.alignment = TextAnchor.MiddleCenter; s.fontSize = 13;
        return s;
    }

    private class VoxelBlock { public Vector3 position; public string colorName; }

    private List<VoxelBlock> BuildReferenceModelPreviewBlocks(int maxBlocks)
    {
        List<VoxelBlock> result = new List<VoxelBlock>();
        if (referenceModel == null || referenceModel.blocks == null) return result;
        float cx = (Mathf.Max(1, referenceModel.sizeX) - 1) * 0.5f;
        float cy = (Mathf.Max(1, referenceModel.sizeY) - 1) * 0.5f;
        float cz = (Mathf.Max(1, referenceModel.sizeZ) - 1) * 0.5f;
        foreach (CubeLandVoxelModelBlock block in referenceModel.blocks)
        {
            if (block == null) continue;
            if (onlyShellDepth >= 0 && GetVoxelShellDepth(block) != onlyShellDepth) continue;
            if (result.Count >= maxBlocks) break;
            result.Add(new VoxelBlock
            {
                position = new Vector3(block.x - cx, block.y - cy, block.z - cz) * 0.52f,
                colorName = string.IsNullOrWhiteSpace(block.colorName) ? "Red" : block.colorName
            });
        }
        return result;
    }

    private List<VoxelBlock> BuildPreviewBlocks(int maxBlocks)
    {
        List<VoxelBlock> result = new List<VoxelBlock>();
        int stackCount = Mathf.Max(1, data.stacks.Count);
        for (int s = 0; s < data.stacks.Count; s++)
        {
            CubeLandStackData stack = data.stacks[s];
            if (stack == null || stack.shells == null) continue;
            float xCenter = (s - (stackCount - 1) * .5f) * 2.5f;
            int y = 0;
            foreach (CubeLandShellData sh in stack.shells)
            {
                if (sh == null) continue;
                int count = Mathf.Clamp(sh.count, 0, 9999);
                for (int i = 0; i < count; i++)
                {
                    if (result.Count >= maxBlocks) return result;
                    int lx = i % 4, lz = (i / 4) % 4, ly = i / 16;
                    result.Add(new VoxelBlock
                    {
                        position = new Vector3(xCenter + (lx - 1.5f) * .52f,
                            y * .52f + ly * .52f, (lz - 1.5f) * .52f),
                        colorName = sh.colorName
                    });
                }
                y += Mathf.Max(1, Mathf.CeilToInt(count / 16f));
            }
        }
        return result;
    }

    private Color GetColor(string name)
    {
        int i = Array.IndexOf(colorNames, name);
        return colors[i < 0 ? 0 : i];
    }

    private void SwapShells(CubeLandStackData stack, int a, int b)
    { CubeLandShellData t = stack.shells[a]; stack.shells[a] = stack.shells[b]; stack.shells[b] = t; }

    private void SetStackCount(int targetCount)
    {
        targetCount = Mathf.Clamp(targetCount, 1, 5);
        if (data.stacks == null)
            data.stacks = new List<CubeLandStackData>();

        while (data.stacks.Count < targetCount)
            AddStack();

        while (data.stacks.Count > targetCount)
            data.stacks.RemoveAt(data.stacks.Count - 1);

        for (int i = 0; i < data.stacks.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(data.stacks[i].stackName))
                data.stacks[i].stackName = "Stack " + (i + 1);
        }

        status = "Da cap nhat so Stack: " + data.stacks.Count;
        GUI.changed = true;
        Repaint();
    }

    private void AddStack()
    {
        if (data.stacks == null) data.stacks = new List<CubeLandStackData>();
        if (data.stacks.Count >= 5)
        {
            status = "Moi level chi duoc toi da 5 Stack.";
            Repaint();
            return;
        }
        CubeLandStackData s = new CubeLandStackData { stackName = "Stack " + (data.stacks.Count + 1) };
        data.stacks.Add(s);
        status = "Da them Stack. Chon mau va bam + de them Cell.";
    }

    private void AddShell(CubeLandStackData stack, string colorName = null, int count = 1)
    {
        if (stack.shells == null) stack.shells = new List<CubeLandShellData>();
        stack.shells.Add(new CubeLandShellData
        {
            colorName = colorName ?? colorNames[selectedColorIndex],
            count = Mathf.Clamp(count, 1, 9999)
        });
        status = "Da them Cell " + (colorName ?? colorNames[selectedColorIndex]) + ".";
    }

    private void CreateNewLevel()
    {
        if (!EditorUtility.DisplayDialog("Level moi", "Tao level moi va xoa du lieu dang hien thi?", "Tao moi", "Huy")) return;
        data = new CubeLandLevelData { levelName = "Level_01", difficulty = 1 };
        AddStack(); status = "Da tao level moi.";
    }

    private void SaveLevel()
    {
        string dir = Path.Combine(Application.dataPath, "Levels");
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        string path = EditorUtility.SaveFilePanel("Luu Cube Land Level", dir, data.levelName + ".json", "json");
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            File.WriteAllText(path, JsonUtility.ToJson(data, true));
            if (path.StartsWith(Application.dataPath)) AssetDatabase.Refresh();
            status = "Da luu level: " + path;
        }
        catch (Exception ex) { status = "Loi luu JSON: " + ex.Message; Debug.LogException(ex); }
    }

    private void LoadLevel()
    {
        string path = EditorUtility.OpenFilePanel("Mo Cube Land Level", "", "json");
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            CubeLandLevelData loaded = JsonUtility.FromJson<CubeLandLevelData>(File.ReadAllText(path));
            if (loaded == null || loaded.stacks == null) { status = "File JSON khong dung dinh dang level."; return; }
            data = loaded;
            if (data.stacks.Count > 5)
            {
                data.stacks.RemoveRange(5, data.stacks.Count - 5);
                status = "Level co hon 5 Stack; da giu lai 5 Stack dau tien.";
            }
            else status = "Da mo level: " + data.levelName;
            Repaint();
        }
        catch (Exception ex) { status = "Loi doc JSON: " + ex.Message; Debug.LogException(ex); }
    }
}
