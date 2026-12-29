using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Cube Land Puzzle runtime prototype.
/// Loads voxel JSON from Resources, creates color shooters, fires a queue of up to
/// five bullets, tracks remaining blocks, and supports rotating the voxel model
/// with the RIGHT mouse button (left mouse remains reserved for shooting).
/// </summary>
public class CubeLandPrototype : MonoBehaviour
{
    [Header("Level JSON")]
    [SerializeField] private string levelResourcePath = "Levels/Voxel_Level_01";

    [Header("Voxel Settings")]
    [SerializeField] private float voxelSpacing = 1f;
    [SerializeField] private float voxelScale = 0.95f;

    [Header("Camera")]
    [SerializeField] private Vector3 cameraPosition = new Vector3(7f, 7f, -12f);
    [SerializeField] private float cameraFieldOfView = 48f;
    [SerializeField] private bool autoFitCamera = true;
    [SerializeField, Range(1.05f, 1.8f)] private float cameraFitPadding = 1.25f;

    [Header("Model Position")]
    [SerializeField] private Vector3 modelPositionOffset = new Vector3(0f, 2f, 0f);

    [Header("Model Rotation")]
    [SerializeField] private bool enableModelRotation = true;
    [Tooltip("Initial Y rotation. Try 180, 0, 90, or 270 degrees to face the animal toward the camera.")]
    [SerializeField] private float initialModelRotationY = 180f;
    [SerializeField] private float modelRotationSpeed = 0.5f;
    [SerializeField] private float autoRotationSpeed = 10f;
    [Header("Ammo Queue")]
    [SerializeField] private int queueSize = 5;
    [SerializeField] private float queueSpacing = 0.48f;
    [SerializeField] private float queueMoveDelay = 0.05f;
    [SerializeField] private float bulletTravelDuration = 0.28f;
    [SerializeField] private float bulletSpeed = 18f;
    [SerializeField] private float burstInterval = 0.04f;
    [SerializeField] private float bulletArcHeight = 0f;
    [SerializeField] private Vector3 bulletSpawnOffset = new Vector3(0f, 0.35f, 0f);

    [Header("Shell Count Display")]
    [SerializeField] private float shellLabelHeight = 0.8f;
    [SerializeField] private float shellLabelCharacterSize = 0.09f;
    [SerializeField] private int shellLabelFontSize = 64;
    [SerializeField] private Color shellLabelColor = Color.white;
    [SerializeField] private bool faceShellLabelsToCamera = true;

    private static readonly string[] ColorNames =
    {
        "Red", "Dark Red", "Yellow", "Green", "Blue", "Cyan",
        "White", "Black", "Peach", "Orange", "Purple", "Pink"
    };

    // Palette can bang giua voi Editor: giam mau neon va tach ro Peach/Pink/Orange.
    private static readonly Color[] Colors =
    {
        new Color(0.78f, 0.075f, 0.085f), // Red
        new Color(0.38f, 0.035f, 0.055f), // Dark Red
        new Color(0.88f, 0.66f, 0.075f),  // Yellow
        new Color(0.10f, 0.52f, 0.20f),   // Green
        new Color(0.075f, 0.29f, 0.72f),  // Blue
        new Color(0.035f, 0.55f, 0.60f),  // Cyan
        new Color(0.82f, 0.84f, 0.82f),   // White
        new Color(0.075f, 0.08f, 0.095f), // Black
        new Color(0.76f, 0.43f, 0.30f),   // Peach / warm terracotta
        new Color(0.86f, 0.29f, 0.055f),  // Orange
        new Color(0.47f, 0.13f, 0.66f),   // Purple
        new Color(0.76f, 0.19f, 0.39f)    // Pink
    };

    private class BlockInfo : MonoBehaviour
    {
        public int colorId;
        public bool hasCustomColor;
        public Color customColor = Color.white;
        public int health = 1;
        public bool isLock;
        public bool isLocked;
        public bool isDestroyed;
        public Renderer blockRenderer;
        public Vector3Int gridPosition;
        public bool hasGridPosition;
        public int shellId = -1;
    }

    private class ShellCounter
    {
        public int shellId;
        public int remaining;
        public GameObject labelObject;
        public TextMesh textMesh;
    }

    [Serializable]
    private class RuntimeVoxelLevelData
    {
        public string levelName;
        public int sizeX, sizeY, sizeZ;
        public List<RuntimeVoxelBlockData> blocks;
    }

    [Serializable]
    private class RuntimeVoxelBlockData
    {
        public int x, y, z;
        public string colorName;
        public string colorHex;
    }

    [Serializable]
    private class RuntimeLevelData
    {
        public string levelName;
        public int difficulty;
        public List<RuntimeStackData> stacks;
    }

    [Serializable]
    private class RuntimeStackData
    {
        public string stackName;
        public List<RuntimeShellData> shells;
    }

    [Serializable]
    private class RuntimeShellData
    {
        public string colorName;
        public int count;
    }

    private Camera gameCamera;
    private Transform modelRoot;
    private bool isDraggingModel;
    private Vector3 lastMousePosition;
    private CellBoardUI activeCellBoard;

    private int selectedColor, totalBlocks, destroyedBlocks, shots, shotLimit, locksRemaining;
    private bool isVictory, isGameOver, levelStarted, isQueueRunning;
    private string message = "";

    private readonly int[] ammoByColor = new int[12];
    private readonly TextMesh[] shooterCountLabels = new TextMesh[12];
    private readonly List<GameObject> queuedBullets = new List<GameObject>();
    private readonly List<GameObject> levelObjects = new List<GameObject>();
    private readonly List<BlockInfo> allBlocks = new List<BlockInfo>();
    private readonly HashSet<BlockInfo> blocksInFlight = new HashSet<BlockInfo>();
    private readonly Dictionary<int, ShellCounter> shellCounters = new Dictionary<int, ShellCounter>();
    private int nextShellId;

    private const float QueueStartX = -2.4f;
    private const float QueueY = 0.18f;
    private const float QueueZ = -3.5f;

    private void Start()
    {
        CreateScene();
        StartLevel();
    }

    private void Update()
    {
        UpdateModelRotation();

        if (!levelStarted || isVictory || isGameOver)
        {
            if (Input.GetKeyDown(KeyCode.R) && (isVictory || isGameOver))
                StartLevel();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Alpha1)) SelectColor(0);
        if (Input.GetKeyDown(KeyCode.Alpha2)) SelectColor(1);
        if (Input.GetKeyDown(KeyCode.Alpha3)) SelectColor(2);
        if (Input.GetKeyDown(KeyCode.Alpha4)) SelectColor(3);
        if (Input.GetKeyDown(KeyCode.Alpha5)) SelectColor(4);
        if (Input.GetKeyDown(KeyCode.Alpha6)) SelectColor(5);
        if (Input.GetKeyDown(KeyCode.Alpha7)) SelectColor(6);
        if (Input.GetKeyDown(KeyCode.Alpha8)) SelectColor(7);
        if (Input.GetKeyDown(KeyCode.Alpha9)) SelectColor(8);
        if (Input.GetKeyDown(KeyCode.Alpha0)) SelectColor(9);
        if (Input.GetKeyDown(KeyCode.Minus)) SelectColor(10);
        if (Input.GetKeyDown(KeyCode.Equals)) SelectColor(11);

        if (!Input.GetMouseButtonDown(0) || gameCamera == null) return;

        Ray ray = gameCamera.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 200f)) return;

        string hitName = hit.collider.gameObject.name;
        if (hitName.StartsWith("ShooterColor_", StringComparison.Ordinal))
        {
            string indexText = hitName.Substring("ShooterColor_".Length);
            if (int.TryParse(indexText, out int colorId) && colorId >= 0 && colorId < Colors.Length)
            {
                if (!isQueueRunning) StartCoroutine(ShootColorQueue(colorId));
                else message = "Queue dang hoat dong, hay cho mot chut!";
            }
        }
    }

    private void UpdateModelRotation()
    {
        if (!enableModelRotation || modelRoot == null)
            return;

        // Xoay tự động từ phải sang trái
        modelRoot.Rotate(
            Vector3.up,
            autoRotationSpeed * Time.deltaTime,
            Space.World
        );

        // Cho phép người chơi giữ chuột phải để điều khiển xoay
        if (Input.GetMouseButtonDown(1))
        {
            isDraggingModel = true;
            lastMousePosition = Input.mousePosition;
        }

        if (Input.GetMouseButtonUp(1))
            isDraggingModel = false;

        if (Input.GetMouseButton(1) && isDraggingModel)
        {
            Vector3 current = Input.mousePosition;
            float deltaX = current.x - lastMousePosition.x;

            modelRoot.Rotate(
                Vector3.up,
                -deltaX * modelRotationSpeed,
                Space.World
            );

            lastMousePosition = current;
        }
    }

    private void LateUpdate()
    {
        if (gameCamera == null) return;

        if (faceShellLabelsToCamera)
        {
            foreach (ShellCounter counter in shellCounters.Values)
                if (counter != null && counter.labelObject != null)
                    FaceLabelToCamera(counter.labelObject.transform);
        }

        foreach (TextMesh label in shooterCountLabels)
            if (label != null) FaceLabelToCamera(label.transform);
    }

    private void FaceLabelToCamera(Transform labelTransform)
    {
        if (labelTransform == null || gameCamera == null) return;
        Vector3 direction = gameCamera.transform.position - labelTransform.position;
        if (direction.sqrMagnitude > 0.001f)
            labelTransform.rotation = Quaternion.LookRotation(direction);
    }

    private void CreateScene()
    {
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.position = new Vector3(0f, -0.55f, 0.5f);
        ground.transform.localScale = new Vector3(1.6f, 1f, 1.6f);
        ground.GetComponent<Renderer>().material.color = new Color(0.18f, 0.22f, 0.29f);

        GameObject cameraObject = new GameObject("GameCamera");
        gameCamera = cameraObject.AddComponent<Camera>();
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = cameraPosition;
        gameCamera.transform.LookAt(new Vector3(0f, 1.4f, 0.5f));
        gameCamera.fieldOfView = cameraFieldOfView;
        gameCamera.clearFlags = CameraClearFlags.SolidColor;
        gameCamera.backgroundColor = new Color(0.10f, 0.13f, 0.19f);

        GameObject lightObject = new GameObject("MainLight");
        Light mainLight = lightObject.AddComponent<Light>();
        mainLight.type = LightType.Directional;
        mainLight.intensity = 1.05f;
        lightObject.transform.rotation = Quaternion.Euler(38f, -32f, 0f);

        GameObject fillLightObject = new GameObject("VoxelFillLight");
        Light fillLight = fillLightObject.AddComponent<Light>();
        fillLight.type = LightType.Directional;
        fillLight.intensity = 0.28f;
        fillLight.color = new Color(0.68f, 0.76f, 0.90f);
        fillLightObject.transform.rotation = Quaternion.Euler(25f, 145f, 0f);
    }

    private void StartLevel()
    {
        StopAllCoroutines();

        foreach (GameObject obj in levelObjects) if (obj != null) Destroy(obj);
        foreach (GameObject bullet in queuedBullets) if (bullet != null) Destroy(bullet);
        if (modelRoot != null) Destroy(modelRoot.gameObject);

        levelObjects.Clear();
        Array.Clear(shooterCountLabels, 0, shooterCountLabels.Length);
        allBlocks.Clear();
        blocksInFlight.Clear();
        queuedBullets.Clear();
        shellCounters.Clear();
        nextShellId = 0;
        Array.Clear(ammoByColor, 0, ammoByColor.Length);

        selectedColor = totalBlocks = destroyedBlocks = shots = shotLimit = locksRemaining = 0;
        isVictory = isGameOver = isQueueRunning = false;
        levelStarted = false;
        isDraggingModel = false;

        int level = Mathf.Max(1, LevelManager.CurrentLevel);
        if (TryCreateVoxelBlocksFromJson() || TryCreateBlocksFromJson())
        {
            shotLimit = Mathf.Max(1, totalBlocks + 8);
            InitializeAmmo();
            //CreateShooters();
            if (autoFitCamera) FitCameraToLevel();
            levelStarted = true;
            message = "Da tai level JSON: " + levelResourcePath;
            return;
        }

        int width = Mathf.Min(4 + (level - 1) / 2, 8);
        int height = Mathf.Min(2 + (level - 1) / 3, 4);
        int depth = Mathf.Min(2 + (level - 1) / 2, 5);
        locksRemaining = Mathf.Min(1 + (level - 1) / 3, 4);
        shotLimit = Mathf.Max(1, width * height * depth + 8 - level);
        CreateBlocks(width, height, depth, level);
        InitializeAmmo();
        //CreateShooters();
        if (autoFitCamera) FitCameraToLevel();
        levelStarted = true;
        message = "Man " + level + ": Pha cac khoi de hoan thanh.";
    }

    /// <summary>
    /// Automatically frames the complete voxel model and the shooter rows.
    /// Uses world-space renderer bounds so model size/JSON dimensions do not
    /// require manually tuning the camera for each level.
    /// </summary>
    private void FitCameraToLevel()
    {
        if (gameCamera == null || allBlocks.Count == 0) return;

        Bounds bounds = new Bounds(allBlocks[0].transform.position, Vector3.zero);
        bool hasBounds = false;

        foreach (BlockInfo block in allBlocks)
        {
            if (block == null || block.isDestroyed) continue;

            Renderer renderer = block.blockRenderer;
            if (renderer == null) continue;

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        if (!hasBounds) return;

        // Include the full shooter area so the model and controls remain visible.
        bounds.Encapsulate(new Vector3(-3.2f, -0.05f, -5.1f));
        bounds.Encapsulate(new Vector3(3.2f, 0.85f, -3.5f));

        Vector3 target = bounds.center;
        Vector3 oldDirection = gameCamera.transform.position -
                               new Vector3(0f, 1.4f, 0.5f);

        if (oldDirection.sqrMagnitude < 0.001f)
            oldDirection = new Vector3(7f, 7f, -12f);

        Vector3 viewDirection = oldDirection.normalized;

        float verticalHalfAngle = gameCamera.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float horizontalFov = 2f * Mathf.Atan(
            Mathf.Tan(verticalHalfAngle) * Mathf.Max(0.1f, gameCamera.aspect));
        float horizontalHalfAngle = horizontalFov * 0.5f;

        // A bounding sphere is deliberately used for a safe fit while the
        // player rotates the model, preventing corners from leaving the screen.
        float radius = bounds.extents.magnitude;
        float limitingHalfAngle = Mathf.Min(verticalHalfAngle, horizontalHalfAngle);
        float distance = radius / Mathf.Max(0.05f, Mathf.Sin(limitingHalfAngle));
        distance *= Mathf.Max(1.05f, cameraFitPadding);

        gameCamera.transform.position = target + viewDirection * distance;
        gameCamera.transform.LookAt(target);
        gameCamera.nearClipPlane = Mathf.Max(0.05f, distance * 0.01f);
        gameCamera.farClipPlane = Mathf.Max(100f, distance * 5f);
    }

    private void InitializeAmmo()
    {
        Array.Clear(ammoByColor, 0, ammoByColor.Length);
        foreach (BlockInfo block in allBlocks)
            if (block != null && !block.isDestroyed && block.colorId >= 0 && block.colorId < ammoByColor.Length)
                ammoByColor[block.colorId]++;
        for (int i = 0; i < ammoByColor.Length; i++) UpdateShooterCount(i);
    }

    // Public runtime data provider for the automatically generated Cell board.
    // Ammo is counted from actual loaded blocks and split into Cell stacks of <= maxAmmoPerCell.
    public CellBoardData CreateCellBoardData(int requestedColumns = 5, int maxAmmoPerCell = 100)
    {
        if (allBlocks == null || allBlocks.Count == 0) return null;
        requestedColumns = Mathf.Clamp(requestedColumns, 1, 5);
        maxAmmoPerCell = Mathf.Clamp(maxAmmoPerCell, 1, 100);
        int[] counts = new int[ColorNames.Length];
        foreach (BlockInfo b in allBlocks)
            if (b != null && !b.isDestroyed && b.colorId >= 0 && b.colorId < counts.Length) counts[b.colorId]++;

        CellBoardData data = new CellBoardData();
        data.levelName = "Level_" + LevelManager.CurrentLevel;
        data.difficulty = LevelManager.CurrentLevel;
        data.columnCount = 5;
        data.columns = new List<CellColumnData>();
        for (int i = 0; i < 5; i++) data.columns.Add(new CellColumnData { columnName = "Column " + (i + 1), cells = new List<CellData>() });

        // Put ammo stacks in the shortest column so columns stay visually balanced.
        for (int color = 0; color < counts.Length; color++)
        {
            int remaining = counts[color];
            while (remaining > 0)
            {
                int amount = Mathf.Min(maxAmmoPerCell, remaining);
                int targetColumn = 0;
                for (int c = 1; c < 5; c++)
                    if (data.columns[c].cells.Count < data.columns[targetColumn].cells.Count) targetColumn = c;
                data.columns[targetColumn].cells.Add(new CellData { colorName = ColorNames[color], count = amount });
                remaining -= amount;
            }
        }
        // The first item in each column is rendered at the top and is clickable first.
        return data;
    }

    private TextAsset LoadLevelJson()
    {
        TextAsset asset = Resources.Load<TextAsset>(levelResourcePath);
        if (asset == null)
            Debug.LogWarning("Khong tim thay JSON: Resources/" + levelResourcePath + ".json");
        return asset;
    }

    private bool TryCreateVoxelBlocksFromJson()
    {
        TextAsset jsonFile = LoadLevelJson();
        if (jsonFile == null) return false;

        RuntimeVoxelLevelData data;
        try
        {
            data = JsonUtility.FromJson<RuntimeVoxelLevelData>(jsonFile.text);
        }
        catch (Exception ex)
        {
            Debug.LogError("[VOXEL JSON] Không đọc được JSON: " + ex.Message);
            return false;
        }

        if (data == null || data.blocks == null || data.blocks.Count == 0)
        {
            Debug.LogWarning("[VOXEL JSON] JSON không có danh sách blocks.");
            return false;
        }

        // Không loại khối chỉ vì size khai báo trong JSON nhỏ hơn tọa độ thực tế.
        // Trước tiên lấy bounding box từ toàn bộ tọa độ hợp lệ trong danh sách.
        List<RuntimeVoxelBlockData> sourceBlocks = new List<RuntimeVoxelBlockData>();
        int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue;
        int maxX = int.MinValue, maxY = int.MinValue, maxZ = int.MinValue;
        int nullEntries = 0;

        foreach (RuntimeVoxelBlockData voxel in data.blocks)
        {
            if (voxel == null)
            {
                nullEntries++;
                continue;
            }

            sourceBlocks.Add(voxel);
            minX = Mathf.Min(minX, voxel.x);
            minY = Mathf.Min(minY, voxel.y);
            minZ = Mathf.Min(minZ, voxel.z);
            maxX = Mathf.Max(maxX, voxel.x);
            maxY = Mathf.Max(maxY, voxel.y);
            maxZ = Mathf.Max(maxZ, voxel.z);
        }

        if (sourceBlocks.Count == 0)
        {
            Debug.LogError("[VOXEL JSON] Không có voxel hợp lệ.");
            return false;
        }

        // Dịch tọa độ âm về 0 và tự mở rộng kích thước nếu Blender xuất tọa độ vượt size.
        int offsetX = minX < 0 ? -minX : 0;
        int offsetY = minY < 0 ? -minY : 0;
        int offsetZ = minZ < 0 ? -minZ : 0;

        int actualSizeX = maxX + offsetX + 1;
        int actualSizeY = maxY + offsetY + 1;
        int actualSizeZ = maxZ + offsetZ + 1;

        int declaredX = data.sizeX;
        int declaredY = data.sizeY;
        int declaredZ = data.sizeZ;

        int finalSizeX = Mathf.Max(Mathf.Max(1, declaredX), actualSizeX);
        int finalSizeY = Mathf.Max(Mathf.Max(1, declaredY), actualSizeY);
        int finalSizeZ = Mathf.Max(Mathf.Max(1, declaredZ), actualSizeZ);

        if (declaredX != finalSizeX || declaredY != finalSizeY || declaredZ != finalSizeZ ||
            offsetX != 0 || offsetY != 0 || offsetZ != 0)
        {
            Debug.LogWarning(
                "[VOXEL JSON] Kích thước/tọa độ JSON không khớp. " +
                "Declared=(" + declaredX + "," + declaredY + "," + declaredZ + "), " +
                "Used=(" + finalSizeX + "," + finalSizeY + "," + finalSizeZ + "), " +
                "Offset=(" + offsetX + "," + offsetY + "," + offsetZ + "). " +
                "Đã tự căn chỉnh để không bỏ khối."
            );
        }

        // Xóa root cũ nếu có, tránh tạo hai mô hình chồng lên nhau.
        if (modelRoot != null)
        {
            Destroy(modelRoot.gameObject);
            modelRoot = null;
        }

        GameObject rootObject = new GameObject("VoxelModelRoot");

        rootObject.transform.position = new Vector3(
            0f,
            ((finalSizeY - 1) * voxelSpacing * 0.5f) + 0.5f,
            0f
        ) + modelPositionOffset;

        rootObject.transform.rotation = Quaternion.Euler(0f, initialModelRotationY, 0f);
        modelRoot = rootObject.transform;

        // Một ô lưới chỉ chứa một voxel. Nếu JSON có tọa độ trùng,
        // giữ voxel đầu tiên và ghi cảnh báo kèm tọa độ trùng.
        HashSet<Vector3Int> occupied = new HashSet<Vector3Int>();
        int duplicateCount = 0;
        int createdCount = 0;
        int unknownColorCount = 0;

        foreach (RuntimeVoxelBlockData voxel in sourceBlocks)
        {
            Vector3Int grid = new Vector3Int(
                voxel.x + offsetX,
                voxel.y + offsetY,
                voxel.z + offsetZ
            );

            if (grid.x < 0 || grid.x >= finalSizeX ||
                grid.y < 0 || grid.y >= finalSizeY ||
                grid.z < 0 || grid.z >= finalSizeZ)
            {
                Debug.LogError("[VOXEL JSON] Vẫn có tọa độ ngoài phạm vi sau căn chỉnh: " + grid);
                continue;
            }

            if (!occupied.Add(grid))
            {
                duplicateCount++;
                Debug.LogWarning("[VOXEL JSON] Tọa độ trùng, bỏ qua bản ghi sau: " + grid);
                continue;
            }

            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = "Voxel_" + grid.x + "_" + grid.y + "_" + grid.z;
            obj.transform.SetParent(modelRoot, false);

            // Đặt trực tiếp localPosition theo bounding box đã chuẩn hóa.
            obj.transform.localPosition = new Vector3(
                (grid.x - (finalSizeX - 1) * 0.5f) * voxelSpacing,
                (grid.y - (finalSizeY - 1) * 0.5f) * voxelSpacing,
                (grid.z - (finalSizeZ - 1) * 0.5f) * voxelSpacing
            );
            obj.transform.localRotation = Quaternion.identity;
            obj.transform.localScale = Vector3.one * voxelScale;

            BlockInfo info = obj.AddComponent<BlockInfo>();
            info.colorId = GetRuntimeColorId(voxel.colorName);
            info.hasCustomColor = TryParseHexColor(voxel.colorHex, out Color exactColor);
            if (info.hasCustomColor) info.customColor = exactColor;
            else if (string.IsNullOrWhiteSpace(voxel.colorName))
                Debug.LogWarning("[VOXEL JSON] Voxel " + grid + " không có colorName; dùng Red.");

            info.health = 1;
            info.isLock = false;
            info.isLocked = false;
            info.isDestroyed = false;
            info.blockRenderer = obj.GetComponent<Renderer>();
            info.gridPosition = grid;
            info.hasGridPosition = true;
            info.shellId = -1;

            ApplyBlockAppearance(info);
            allBlocks.Add(info);
            levelObjects.Add(obj);
            createdCount++;
        }

        if (createdCount == 0)
        {
            Destroy(rootObject);
            modelRoot = null;
            Debug.LogError("[VOXEL JSON] Không tạo được voxel nào. Kiểm tra tọa độ và JSON.");
            return false;
        }

        totalBlocks = createdCount;

        Debug.Log(
            "[VOXEL IMPORT REPORT] Level=" + data.levelName +
            " | JSON entries=" + data.blocks.Count +
            " | Null entries=" + nullEntries +
            " | Created=" + createdCount +
            " | Duplicate coordinates=" + duplicateCount +
            " | Final size=(" + finalSizeX + "," + finalSizeY + "," + finalSizeZ + ")" +
            " | Bounds min=(" + minX + "," + minY + "," + minZ + ")" +
            " max=(" + maxX + "," + maxY + "," + maxZ + ")"
        );

        return true;
    }

    private bool TryCreateBlocksFromJson()
    {
        TextAsset jsonFile = LoadLevelJson();
        if (jsonFile == null) return false;

        RuntimeLevelData data;
        try { data = JsonUtility.FromJson<RuntimeLevelData>(jsonFile.text); }
        catch (Exception ex) { Debug.LogWarning("Loi doc Stack/Shell JSON: " + ex.Message); return false; }

        if (data == null || data.stacks == null || data.stacks.Count == 0) return false;

        int stackCount = data.stacks.Count;
        for (int s = 0; s < stackCount; s++)
        {
            RuntimeStackData stack = data.stacks[s];
            if (stack == null || stack.shells == null) continue;

            float xCenter = (s - (stackCount - 1) * 0.5f) * 2.5f;
            int shellBaseY = 0;
            foreach (RuntimeShellData shell in stack.shells)
            {
                if (shell == null) continue;
                int count = Mathf.Clamp(shell.count, 0, 9999);
                int colorId = GetRuntimeColorId(shell.colorName);
                if (count <= 0) continue;
                int blocksPerLayer = 16;
                int layerCount = Mathf.CeilToInt(count / (float)blocksPerLayer);
                int shellId = CreateShellCounter(count, new Vector3(
                    xCenter, shellBaseY * 0.52f + layerCount * 0.52f + shellLabelHeight, 0f));

                for (int i = 0; i < count; i++)
                {
                    int localX = i % 4, localZ = (i / 4) % 4, localY = i / 16;
                    GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    obj.name = "Block_" + s + "_" + shellId + "_" + i;
                    obj.transform.position = new Vector3(
                        xCenter + (localX - 1.5f) * 0.52f,
                        shellBaseY * 0.52f + localY * 0.52f + 0.5f,
                        (localZ - 1.5f) * 0.52f);
                    obj.transform.localScale = Vector3.one * 0.48f;

                    BlockInfo info = obj.AddComponent<BlockInfo>();
                    info.colorId = colorId;
                    info.health = 1;
                    info.blockRenderer = obj.GetComponent<Renderer>();
                    info.shellId = shellId;
                    ApplyBlockAppearance(info);
                    allBlocks.Add(info);
                    levelObjects.Add(obj);
                    totalBlocks++;
                }
                shellBaseY += Mathf.Max(1, layerCount);
            }
        }

        if (totalBlocks == 0) return false;
        Debug.Log("Da tai Stack/Shell level: " + data.levelName + " | So khoi: " + totalBlocks);
        return true;
    }

    private int CreateShellCounter(int count, Vector3 labelPosition)
    {
        int id = nextShellId++;
        GameObject label = new GameObject("ShellCount_" + id);
        label.transform.position = labelPosition;
        TextMesh text = label.AddComponent<TextMesh>();
        text.text = count.ToString();
        text.fontSize = shellLabelFontSize;
        text.characterSize = shellLabelCharacterSize;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = shellLabelColor;
        text.fontStyle = FontStyle.Bold;
        MeshRenderer meshRenderer = label.GetComponent<MeshRenderer>();
        if (meshRenderer != null) meshRenderer.sortingOrder = 10;

        shellCounters[id] = new ShellCounter { shellId = id, remaining = count, labelObject = label, textMesh = text };
        levelObjects.Add(label);
        return id;
    }

    private void UpdateShellCounter(int shellId)
    {
        if (shellId < 0 || !shellCounters.TryGetValue(shellId, out ShellCounter counter) || counter == null) return;
        counter.remaining = Mathf.Max(0, counter.remaining - 1);
        if (counter.remaining <= 0)
        {
            if (counter.labelObject != null)
            {
                levelObjects.Remove(counter.labelObject);
                Destroy(counter.labelObject);
            }
            shellCounters.Remove(shellId);
        }
        else if (counter.textMesh != null) counter.textMesh.text = counter.remaining.ToString();
    }

    private bool TryParseHexColor(string hex, out Color color)
    {
        color = Color.white;
        if (string.IsNullOrWhiteSpace(hex)) return false;
        string value = hex.Trim();
        if (!value.StartsWith("#")) value = "#" + value;
        return ColorUtility.TryParseHtmlString(value, out color);
    }

    private int GetRuntimeColorId(string colorName)
    {
        string normalized = (colorName ?? "").Trim().ToLowerInvariant();
        switch (normalized)
        {
            case "red": case "do": return 0;
            case "dark red": case "darkred": case "do dam": return 1;
            case "yellow": case "vang": return 2;
            case "green": case "xanh la": return 3;
            case "blue": case "xanh duong": return 4;
            case "cyan": return 5;
            case "white": case "trang": return 6;
            case "black": case "den": return 7;
            case "peach": case "dao": return 8;
            case "orange": case "cam": return 9;
            case "purple": case "tim": return 10;
            case "pink": case "hong": return 11;
            default:
                Debug.LogWarning("Khong nhan dien mau '" + colorName + "'. Tam dung mau Red.");
                return 0;
        }
    }

    private void CreateBlocks(int width, int height, int depth, int level)
    {
        HashSet<string> lockPositions = new HashSet<string>();
        for (int i = 0; i < locksRemaining; i++)
        {
            int x = (i % 2 == 0) ? 0 : width - 1;
            lockPositions.Add(x + "_" + (height - 1) + "_0");
        }

        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                for (int z = 0; z < depth; z++)
                {
                    GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    obj.name = "Block_" + x + "_" + y + "_" + z;
                    float xOffset = (width - 1) / 2f;
                    obj.transform.position = new Vector3(x - xOffset, y + 0.5f, z * 1.05f);
                    obj.transform.localScale = Vector3.one * 0.95f;

                    BlockInfo info = obj.AddComponent<BlockInfo>();
                    info.colorId = UnityEngine.Random.Range(0, Colors.Length);
                    info.blockRenderer = obj.GetComponent<Renderer>();
                    info.hasGridPosition = true;
                    info.gridPosition = new Vector3Int(x, y, z);
                    info.isLock = lockPositions.Contains(x + "_" + y + "_" + z);
                    info.health = (level >= 3 && y == 0 && x % 2 == 0) ? 2 : 1;
                    info.isLocked = z > 0 && locksRemaining > 0;
                    ApplyBlockAppearance(info);
                    allBlocks.Add(info);
                    levelObjects.Add(obj);
                    totalBlocks++;
                }
    }

    private void ApplyBlockAppearance(BlockInfo info)
    {
        if (info == null || info.blockRenderer == null) return;
        int colorIndex = Mathf.Clamp(info.colorId, 0, Colors.Length - 1);
        Color color = info.hasCustomColor ? info.customColor : Colors[colorIndex];
        if (info.isLock) color = Color.Lerp(color, new Color(0.92f, 0.84f, 0.66f), 0.16f);
        else if (info.health > 1) color = Color.Lerp(color, new Color(0.12f, 0.12f, 0.13f), 0.10f);
        if (info.isLocked) color = Color.Lerp(color, new Color(0.40f, 0.41f, 0.43f), 0.35f);
        Material material = info.blockRenderer.material;
        material.color = color;
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.025f);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.025f);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
    }

    private void CreateShooters()
    {
        for (int i = 0; i < Colors.Length; i++)
        {
            int row = i / 6, col = i % 6;
            float x = (col - 2.5f) * 1.05f;
            float z = -5.0f + row * 1.2f;

            GameObject baseObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseObject.name = "ShooterBase_" + i;
            baseObject.transform.position = new Vector3(x, -0.28f, z);
            baseObject.transform.localScale = new Vector3(0.75f, 0.25f, 0.65f);
            baseObject.GetComponent<Renderer>().material.color = new Color(0.25f, 0.28f, 0.34f);
            Collider baseCollider = baseObject.GetComponent<Collider>();
            if (baseCollider != null) Destroy(baseCollider);
            levelObjects.Add(baseObject);

            GameObject cannon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cannon.name = "ShooterColor_" + i;
            cannon.transform.position = new Vector3(x, 0.12f, z);
            cannon.transform.localScale = Vector3.one * 0.48f;
            cannon.GetComponent<Renderer>().material.color = Colors[i];
            levelObjects.Add(cannon);

            GameObject countObject = new GameObject("ShooterCount_" + i);
            countObject.transform.position = new Vector3(x, 0.65f, z);
            TextMesh countText = countObject.AddComponent<TextMesh>();
            countText.text = ammoByColor[i].ToString();
            countText.fontSize = 48;
            countText.characterSize = 0.07f;
            countText.anchor = TextAnchor.MiddleCenter;
            countText.alignment = TextAlignment.Center;
            countText.color = Color.white;
            countText.fontStyle = FontStyle.Bold;
            shooterCountLabels[i] = countText;
            levelObjects.Add(countObject);
        }
    }

    private void UpdateShooterCount(int colorId)
    {
        if (colorId < 0 || colorId >= shooterCountLabels.Length) return;
        if (shooterCountLabels[colorId] != null)
            shooterCountLabels[colorId].text = Mathf.Max(0, ammoByColor[colorId]).ToString();
    }

    // Kiểm tra đường bay từ vị trí bắn Queue đến mục tiêu.
    // Nếu raycast chạm block khác trước target, target đang bị che.
    private bool IsBlockExposed(BlockInfo target, int colorId)
    {
        if (target == null || target.isDestroyed || target.isLocked)
            return false;

        Vector3 start = GetQueueBulletSpawnPosition(colorId, 0);
        Vector3 end = target.transform.position;
        Vector3 direction = end - start;
        float distance = direction.magnitude;

        if (distance <= 0.01f)
            return true;

        RaycastHit[] hits = Physics.RaycastAll(
            start,
            direction.normalized,
            distance + 0.05f
        );

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            BlockInfo hitBlock = hit.collider.GetComponent<BlockInfo>();
            if (hitBlock == null || hitBlock.isDestroyed)
                continue;

            return hitBlock == target;
        }

        return false;
    }

    // Điểm xuất phát world-space, không phụ thuộc Shooter cũ.
    private Vector3 GetQueueBulletSpawnPosition(int colorId, int queueIndex)
    {
        if (gameCamera == null)
            return new Vector3(-2.4f + queueIndex * queueSpacing, 0.5f, -3.5f);

        // Điểm xuất hiện nằm trong màn hình Camera
        float viewportX = 0.42f + queueIndex * 0.04f;
        float viewportY = 0.12f;

        // Khoảng cách trước Camera
        float depth = 5f;

        Vector3 spawnPosition = gameCamera.ViewportToWorldPoint(
            new Vector3(viewportX, viewportY, depth)
        );

        Debug.Log("[BULLET SPAWN] Vị trí: " + spawnPosition);

        return spawnPosition;
    }

    private Vector3 GetShooterPosition(int colorId)
    {
        return GetQueueBulletSpawnPosition(colorId, 0);
    }

    private GameObject CreateQueueBullet(int colorId, int queueIndex)
    {
        GameObject bullet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bullet.name = "QueuedBullet_" + ColorNames[colorId];
        bullet.transform.position = new Vector3(QueueStartX + queueIndex * queueSpacing, QueueY, QueueZ);
        bullet.transform.localScale = Vector3.one * 0.24f;
        bullet.GetComponent<Renderer>().material.color = Colors[colorId];
        Collider bulletCollider = bullet.GetComponent<Collider>();
        if (bulletCollider != null) Destroy(bulletCollider);
        queuedBullets.Add(bullet);
        return bullet;
    }

    private void SelectColor(int colorId)
    {
        selectedColor = Mathf.Clamp(colorId, 0, Colors.Length - 1);
        message = "Da chon mau: " + ColorNames[selectedColor];
    }

    private IEnumerator ShootColorQueue(int colorId)
    {
        if (isQueueRunning || colorId < 0 || colorId >= Colors.Length) yield break;
        if (ammoByColor[colorId] <= 0)
        {
            message = "Stack mau " + ColorNames[colorId] + " da het dan!";
            yield break;
        }

        isQueueRunning = true;
        selectedColor = colorId;
        List<GameObject> currentQueue = new List<GameObject>();
        int transferCount = Mathf.Min(Mathf.Max(1, queueSize), ammoByColor[colorId]);

        for (int i = 0; i < transferCount; i++)
        {
            if (isVictory || isGameOver) break;
            ammoByColor[colorId]--;
            UpdateShooterCount(colorId);
            currentQueue.Add(CreateQueueBullet(colorId, currentQueue.Count));
            yield return new WaitForSeconds(queueMoveDelay);
        }

        int fired = 0;
        for (int i = 0; i < currentQueue.Count; i++)
        {
            if (isVictory || isGameOver || shots >= shotLimit) break;
            BlockInfo target = FindVisibleTarget(colorId);
            if (target == null)
            {
                message = "Khong co block mau " + ColorNames[colorId] + " dang lo ra.";
                break;
            }

            GameObject bullet = currentQueue[i];
            if (bullet != null)
            {
                yield return StartCoroutine(MoveBulletToTarget(bullet, target.transform.position));
                queuedBullets.Remove(bullet);
                Destroy(bullet);
                currentQueue[i] = null;
            }
            if (target != null && !target.isDestroyed)
            {
                yield return StartCoroutine(ApplyHit(target, colorId));
                fired++;
            }
            yield return new WaitForSeconds(0.08f);
        }

        for (int i = 0; i < currentQueue.Count; i++)
        {
            GameObject bullet = currentQueue[i];
            if (bullet != null)
            {
                Destroy(bullet);
                queuedBullets.Remove(bullet);
                ammoByColor[colorId]++;
                UpdateShooterCount(colorId);
            }
        }

        isQueueRunning = false;
        if (!isVictory && !isGameOver)
            message = fired > 0 ? "Da ban " + fired + " vien mau " + ColorNames[colorId] + "." : "Khong co muc tieu phu hop de ban.";
    }

    private BlockInfo FindVisibleTarget(int colorId)
    {
        Vector3 spawnPosition = GetQueueBulletSpawnPosition(colorId, 0);

        return allBlocks
            .Where(block =>
                block != null &&
                !block.isDestroyed &&
                !block.isLocked &&
                !blocksInFlight.Contains(block) &&
                block.colorId == colorId &&
                IsBlockExposed(block, colorId))
            .OrderBy(block =>
                (block.transform.position - spawnPosition).sqrMagnitude)
            .FirstOrDefault();
    }

    private IEnumerator MoveBulletToTarget(
        GameObject bullet,
        Vector3 targetPosition)
    {
        if (bullet == null)
            yield break;

        Vector3 startPosition = bullet.transform.position;
        Vector3 travelVector = targetPosition - startPosition;
        float distance = travelVector.magnitude;

        if (distance <= 0.001f)
        {
            bullet.transform.position = targetPosition;
            yield break;
        }

        Vector3 direction = travelVector.normalized;
        float speed = Mathf.Max(0.1f, bulletSpeed);
        float duration = Mathf.Max(0.05f, distance / speed);
        float elapsed = 0f;

        while (elapsed < duration && bullet != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            Vector3 position = Vector3.Lerp(startPosition, targetPosition, t);
            if (bulletArcHeight > 0f)
                position += Vector3.up * (Mathf.Sin(t * Mathf.PI) * bulletArcHeight);

            bullet.transform.position = position;

            if (direction.sqrMagnitude > 0.001f)
                bullet.transform.rotation = Quaternion.LookRotation(direction);

            yield return null;
        }

        if (bullet != null)
            bullet.transform.position = targetPosition;
    }

    private IEnumerator ApplyHit(BlockInfo block, int bulletColorId)
    {
        if (block == null || block.isDestroyed || block.isLocked || block.colorId != bulletColorId)
        {
            ammoByColor[bulletColorId]++;
            UpdateShooterCount(bulletColorId);
            yield break;
        }
        if (shots >= shotLimit)
        {
            EndGame(false);
            ammoByColor[bulletColorId]++;
            UpdateShooterCount(bulletColorId);
            yield break;
        }

        shots++;
        blocksInFlight.Add(block);
        block.health--;

        if (block.health > 0)
        {
            if (block.blockRenderer != null)
                block.blockRenderer.material.color = Color.Lerp(Colors[block.colorId], Color.black, 0.25f);
            message = "Block con " + block.health + " mau.";
        }
        else
        {
            Vector3 position = block.transform.position;
            Color burstColor = block.hasCustomColor ? block.customColor : Colors[block.colorId];
            bool wasLock = block.isLock;
            UpdateShellCounter(block.shellId);
            block.isDestroyed = true;
            destroyedBlocks++;
            allBlocks.Remove(block);
            levelObjects.Remove(block.gameObject);
            Destroy(block.gameObject);
            CreateBurst(position, burstColor);

            if (wasLock)
            {
                locksRemaining--;
                if (locksRemaining <= 0)
                {
                    UnlockAllBlocks();
                    message = "Da mo khoa cac block!";
                }
                else message = "Da pha khoa! Con " + locksRemaining + " khoa.";
            }
            else message = "Pha block thanh cong!";
        }

        blocksInFlight.Remove(block);
        if (destroyedBlocks >= totalBlocks) EndGame(true);
        else if (shots >= shotLimit) EndGame(false);
        yield return null;
    }

    private void UnlockAllBlocks()
    {
        foreach (BlockInfo block in allBlocks)
        {
            if (block == null || block.isDestroyed) continue;
            block.isLocked = false;
            ApplyBlockAppearance(block);
        }
    }

    private void EndGame(bool won)
    {
        isVictory = won;
        isGameOver = !won;
        message = won
            ? (LevelManager.CurrentLevel >= LevelManager.GetMaxLevel()
                ? "CHIEN THANG! Ban da hoan thanh tat ca man!"
                : "CHIEN THANG! Bam R de choi lai man nay.")
            : "BAN DA THUA! Bam R de thu lai man nay.";
    }

    private void CreateBurst(Vector3 position, Color color)
    {
        for (int i = 0; i < 7; i++)
        {
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = "BreakParticle";
            piece.transform.position = position;
            piece.transform.localScale = Vector3.one * 0.16f;
            piece.GetComponent<Renderer>().material.color = color;
            Collider pieceCollider = piece.GetComponent<Collider>();
            if (pieceCollider != null) Destroy(pieceCollider);
            Vector3 direction = UnityEngine.Random.onUnitSphere;
            direction.y = Mathf.Abs(direction.y) + 0.3f;
            StartCoroutine(AnimateParticle(piece, direction.normalized * UnityEngine.Random.Range(1.5f, 3f)));
        }
    }

    private IEnumerator AnimateParticle(GameObject piece, Vector3 velocity)
    {
        float duration = 0.35f, elapsed = 0f;
        while (elapsed < duration && piece != null)
        {
            float delta = Time.deltaTime;
            elapsed += delta;
            piece.transform.position += velocity * delta;
            piece.transform.localScale = Vector3.Lerp(Vector3.one * 0.16f, Vector3.zero, elapsed / duration);
            yield return null;
        }
        if (piece != null) Destroy(piece);
    }

    // Called by CellBoardUI whenever a Cell is moved into the 5-slot Queue.
    // The Queue UI is now the source of ammo; legacy ammoByColor is not consumed here.
    public void ProcessCellQueue(CellBoardUI board)
    {
        Debug.Log(
            "[QUEUE DEBUG] ProcessCellQueue được gọi"
            + " | board null: " + (board == null)
            + " | isQueueRunning: " + isQueueRunning
            + " | levelStarted: " + levelStarted
            + " | isVictory: " + isVictory
            + " | isGameOver: " + isGameOver
        );

        if (board == null)
        {
            Debug.LogError("[QUEUE DEBUG] Board đang null!");
            return;
        }

        if (isQueueRunning)
        {
            Debug.LogWarning("[QUEUE DEBUG] Một lượt bắn khác đang chạy!");
            return;
        }

        if (!levelStarted)
        {
            Debug.LogError("[QUEUE DEBUG] Level chưa được khởi tạo!");
            return;
        }

        if (isVictory || isGameOver)
        {
            Debug.LogWarning("[QUEUE DEBUG] Game đã kết thúc!");
            return;
        }

        activeCellBoard = board;
        Debug.Log("[QUEUE DEBUG] Bắt đầu Coroutine bắn!");
        StartCoroutine(ProcessCellQueueRoutine(board));
    }

    private IEnumerator ProcessCellQueueRoutine(CellBoardUI board)
    {
        Debug.Log("[QUEUE] Bắt đầu bắn Burst / tái quét mục tiêu.");
        activeCellBoard = board;
        isQueueRunning = true;

        for (int slotIndex = 0; slotIndex < 5; slotIndex++)
        {
            if (board == null || isVictory || isGameOver) break;

            CellView cell = board.GetQueueCell(slotIndex);
            if (cell == null || cell.Data == null || cell.Data.count <= 0) continue;

            int colorId = GetRuntimeColorId(cell.Data.colorName);
            cell.SetInteractable(false);

            // Snapshot các mục tiêu cùng màu đang lộ tại thời điểm bắt đầu xử lý Cell.
            // Mỗi mục tiêu chỉ được reserve một lần, tránh bắn trùng block.
            List<BlockInfo> visibleTargets = allBlocks
                .Where(block => block != null && !block.isDestroyed && !block.isLocked &&
                    block.colorId == colorId && !blocksInFlight.Contains(block) &&
                    IsBlockExposed(block, colorId))
                .OrderBy(block => (block.transform.position - GetQueueBulletSpawnPosition(colorId, slotIndex)).sqrMagnitude)
                .ToList();

            int launchCount = Mathf.Min(cell.Data.count, visibleTargets.Count);
            Debug.Log("[BURST] " + ColorNames[colorId] + " | Cell ammo=" + cell.Data.count +
                      " | Block đang lộ=" + visibleTargets.Count + " | Sẽ phóng=" + launchCount);

            if (launchCount <= 0)
            {
                message = "Không có block " + ColorNames[colorId] + " đang lộ; không mất đạn.";
                cell.SetInteractable(true);
                continue;
            }

            int launched = 0;
            for (int i = 0; i < launchCount; i++)
            {
                if (board == null || cell == null || cell.Data == null || isVictory || isGameOver) break;
                if (shots + blocksInFlight.Count >= shotLimit) break;

                BlockInfo target = visibleTargets[i];
                if (target == null || target.isDestroyed || target.isLocked || blocksInFlight.Contains(target)) continue;

                // Reserve target ngay khi phóng để viên tiếp theo không chọn lại.
                blocksInFlight.Add(target);
                GameObject bullet = CreateCellQueueBullet(colorId, slotIndex);
                if (bullet == null)
                {
                    blocksInFlight.Remove(target);
                    continue;
                }

                cell.ConsumeAmmo(1);
                launched++;
                StartCoroutine(BurstBulletHitRoutine(bullet, target, colorId));

                if (i < launchCount - 1)
                    yield return new WaitForSeconds(Mathf.Max(0.01f, burstInterval));
            }

            if (cell != null && cell.Data != null && cell.Data.count <= 0)
                Destroy(cell.gameObject);
            else if (cell != null)
                cell.SetInteractable(true);

            if (launched == 0 && !isVictory && !isGameOver)
                message = "Không thể phóng đạn; Cell được giữ nguyên.";
        }
        if (board != null)
        {
            board.RefreshTopCells();
        }
        isQueueRunning = false;
        Debug.Log("[QUEUE] Kết thúc phát đạn Burst (đạn vẫn đang bay độc lập).");
        if (!isVictory && !isGameOver)
            message = "Đã phóng đạn liên tiếp; các viên đang bay tới mục tiêu.";
    }

    private IEnumerator BurstBulletHitRoutine(GameObject bullet, BlockInfo target, int colorId)
    {
        if (bullet == null || target == null)
        {
            if (target != null) blocksInFlight.Remove(target);
            yield break;
        }

        yield return StartCoroutine(MoveBulletToTarget(bullet, target.transform.position));
        queuedBullets.Remove(bullet);
        if (bullet != null) Destroy(bullet);

        if (target != null && !target.isDestroyed)
            yield return StartCoroutine(ApplyHit(target, colorId));
        else
            blocksInFlight.Remove(target);
    }

    private GameObject CreateCellQueueBullet(int colorId, int slotIndex)
    {
        GameObject bullet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bullet.name = "VISIBLE_BULLET_" + ColorNames[colorId];

        Vector3 spawnPosition = GetQueueBulletSpawnPosition(colorId, slotIndex);

        bullet.transform.position = spawnPosition;
        bullet.transform.localScale = Vector3.one * 0.16f;

        Renderer rend = bullet.GetComponent<Renderer>();

        if (rend != null)
        {
            Material mat = rend.material;
            mat.color = Colors[colorId];

            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Colors[colorId] * 2f);
            }
        }

        Collider col = bullet.GetComponent<Collider>();
        if (col != null)
            Destroy(col);

        // Vệt đạn
        TrailRenderer trail = bullet.AddComponent<TrailRenderer>();
        trail.time = 0.24f;
        trail.startWidth = 0.07f;
        trail.endWidth = 0.005f;
        trail.minVertexDistance = 0.01f;

        Material trailMat = new Material(Shader.Find("Sprites/Default"));
        trail.material = trailMat;

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[]
            {
            new GradientColorKey(Colors[colorId], 0f),
            new GradientColorKey(Colors[colorId], 1f)
            },
            new GradientAlphaKey[]
            {
            new GradientAlphaKey(0f, 0f),
            new GradientAlphaKey(1f, 0.15f),
            new GradientAlphaKey(0f, 1f)
            }
        );

        trail.colorGradient = gradient;

        queuedBullets.Add(bullet);

        Debug.Log(
            "[BULLET CREATED] " + bullet.name +
            " | Position: " + bullet.transform.position +
            " | Scale: " + bullet.transform.localScale
        );

        return bullet;
    }

    private void OnGUI()
    {
        GUIStyle titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
        GUIStyle textStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, normal = { textColor = Color.white } };

        GUI.Label(new Rect(16, 12, 520, 32), "CUBE LAND PUZZLE", titleStyle);
        GUI.Label(new Rect(16, 44, 620, 24), "Level: " + LevelManager.CurrentLevel +
            "   Blocks: " + Mathf.Max(0, totalBlocks - destroyedBlocks) + "/" + totalBlocks +
            "   Shots: " + shots + "/" + shotLimit, textStyle);
        GUI.Label(new Rect(16, 68, 760, 24), message, textStyle);
        GUI.Label(new Rect(16, Screen.height - 34, 900, 24),
            "Chuột trái: bắn màu | Chuột phải + kéo: xoay model | Phím 1-0, - và =: chọn màu | R: chơi lại khi kết thúc",
            textStyle);
        if (isVictory || isGameOver)
        {
            GUIStyle resultStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            GUI.Label(new Rect(Screen.width / 2f - 250, 100, 500, 60), isVictory ? "VICTORY!" : "GAME OVER", resultStyle);
        }
    }
}
