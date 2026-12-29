using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

/// <summary>Runtime builder for Cell board. Builds UI and populates it from voxel counts.</summary>
public class AutoCellBoardUI : MonoBehaviour
{
    [SerializeField] private int columns = 5;
    [SerializeField] private int queueSlots = 5;
    [SerializeField] private Vector2 referenceResolution = new Vector2(1920, 1080);

    private CellBoardUI board;
    private CubeLandPrototype shooter;

    private IEnumerator Start()
    {
        // CubeLandPrototype loads the level in Start. Wait a frame to ensure its voxel data exists.
        yield return null;
        shooter = FindObjectOfType<CubeLandPrototype>();
        if (shooter == null) { Debug.LogError("[Cell UI] Không tìm thấy CubeLandPrototype."); yield break; }
        CreateRuntimeUI();
        CellBoardData data = shooter.CreateCellBoardData(5, 100);
        if (data == null) { Debug.LogError("[Cell UI] Không lấy được dữ liệu Cell từ level."); yield break; }
        board.BuildBoard(data);
        Debug.Log("[Cell UI] Đã tạo bảng Cell từ voxel level.");
    }

    private void CreateRuntimeUI()
    {
        GameObject canvasGO = new GameObject("RuntimeCellCanvas");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceResolution;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();

        if (FindObjectOfType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        // Bottom board panel
        GameObject boardPanel = MakePanel(canvasGO.transform, "ColumnsPanel", new Vector2(0.5f, 0.055f), new Vector2(0.5f, 0.055f), new Vector2(900, 170), new Color(0.04f, 0.05f, 0.09f, 0.42f));
        HorizontalLayoutGroup columnsLayout = boardPanel.AddComponent<HorizontalLayoutGroup>();
        columnsLayout.spacing = 12; columnsLayout.padding = new RectOffset(10, 10, 6, 6);
        columnsLayout.childAlignment = TextAnchor.LowerCenter;
        columnsLayout.childControlWidth = false; columnsLayout.childControlHeight = false;
        columnsLayout.childForceExpandWidth = false; columnsLayout.childForceExpandHeight = false;

        Transform[] columnTransforms = new Transform[columns];
        for (int i = 0; i < columns; i++)
        {
            GameObject col = new GameObject("CellColumn_" + (i + 1));
            col.transform.SetParent(boardPanel.transform, false);
            RectTransform rt = col.AddComponent<RectTransform>(); rt.sizeDelta = new Vector2(160, 150);
            VerticalLayoutGroup v = col.AddComponent<VerticalLayoutGroup>();
            v.spacing = 3; v.padding = new RectOffset(0, 0, 0, 0); v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = false; v.childControlHeight = false; v.childForceExpandWidth = false; v.childForceExpandHeight = false;
            columnTransforms[i] = col.transform;
        }

        // Queue panel above the columns
        GameObject queuePanel = MakePanel(canvasGO.transform, "QueuePanel", new Vector2(0.5f, 0.19f), new Vector2(0.5f, 0.19f), new Vector2(650, 76), new Color(0.04f, 0.05f, 0.09f, 0.50f));
        HorizontalLayoutGroup queueLayout = queuePanel.AddComponent<HorizontalLayoutGroup>();
        queueLayout.spacing = 10; queueLayout.padding = new RectOffset(8, 8, 6, 6);
        queueLayout.childAlignment = TextAnchor.MiddleCenter;
        queueLayout.childControlWidth = false; queueLayout.childControlHeight = false;
        queueLayout.childForceExpandWidth = false; queueLayout.childForceExpandHeight = false;
        Transform[] slots = new Transform[queueSlots];
        for (int i = 0; i < queueSlots; i++)
        {
            GameObject slot = MakePanel(queuePanel.transform, "QueueSlot_" + (i + 1), Vector2.zero, Vector2.zero, new Vector2(112, 62), new Color(0.12f, 0.13f, 0.17f, 0.8f));
            slots[i] = slot.transform;
        }

        // Create a hidden runtime prefab template that CellBoardUI can clone.
        GameObject prefabGO = new GameObject("CellPrefab_Source");
        prefabGO.transform.SetParent(canvasGO.transform, false);
        Image prefabImage = prefabGO.AddComponent<Image>();
        Button prefabButton = prefabGO.AddComponent<Button>(); prefabButton.targetGraphic = prefabImage;
        RectTransform prefabRT = prefabGO.GetComponent<RectTransform>(); prefabRT.sizeDelta = new Vector2(145, 34);
        GameObject textGO = new GameObject("CountText"); textGO.transform.SetParent(prefabGO.transform, false);
        RectTransform textRT = textGO.AddComponent<RectTransform>(); textRT.anchorMin = Vector2.zero; textRT.anchorMax = Vector2.one; textRT.offsetMin = Vector2.zero; textRT.offsetMax = Vector2.zero;
        TMP_Text tmp = textGO.AddComponent<TextMeshProUGUI>(); tmp.fontSize = 22; tmp.alignment = TextAlignmentOptions.Center; tmp.color = Color.white; tmp.fontStyle = FontStyles.Bold;
        CellView prefabView = prefabGO.AddComponent<CellView>(); prefabGO.SetActive(false);

        board = canvasGO.AddComponent<CellBoardUI>();
        board.InitializeRuntime(prefabView, columnTransforms, slots, shooter);
    }

    private GameObject MakePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name); go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>(); rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = size; rt.anchoredPosition = Vector2.zero;
        Image img = go.AddComponent<Image>(); img.color = color;
        return go;
    }
}
