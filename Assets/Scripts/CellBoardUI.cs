using System.Collections.Generic;
using UnityEngine;

public class CellBoardUI : MonoBehaviour
{
    [SerializeField] private CellView cellPrefab;
    [SerializeField] private Transform[] columnContainers = new Transform[5];
    [SerializeField] private Transform[] queueSlots = new Transform[5];
    [SerializeField] private CubeLandPrototype voxelShooter;
    private CellBoardData boardData;
    private const int MAX_QUEUE_SIZE = 5;

    public void InitializeRuntime(CellView prefab, Transform[] columns, Transform[] slots, CubeLandPrototype shooter)
    {
        cellPrefab = prefab; columnContainers = columns; queueSlots = slots; voxelShooter = shooter;
    }

    public void BuildBoard(CellBoardData data)
    {
        if (data == null || cellPrefab == null || columnContainers == null || queueSlots == null || columnContainers.Length < 5 || queueSlots.Length != 5)
        { Debug.LogError("[Cell UI] BuildBoard thiếu dữ liệu hoặc refs."); return; }
        boardData = data;
        foreach (Transform t in columnContainers) ClearChildren(t);
        foreach (Transform t in queueSlots) ClearChildren(t);
        for (int i = 0; i < 5; i++)
        {
            Transform col = columnContainers[i]; if (col == null) continue;
            bool active = i < data.columnCount && data.columns != null && i < data.columns.Count && data.columns[i] != null;
            col.gameObject.SetActive(active);
            if (!active) continue;
            foreach (CellData cd in data.columns[i].cells)
            {
                if (cd == null || cd.count <= 0) continue;
                CellView view = Instantiate(cellPrefab, col);
                view.gameObject.SetActive(true);
                view.Setup(cd, ColorFor(cd.colorName), OnCellClicked, false);
            }
        }
        RefreshTopCells();
    }

    private void ClearChildren(Transform parent) { if (parent == null) return; for (int i = parent.childCount - 1; i >= 0; i--) Destroy(parent.GetChild(i).gameObject); }
    public void RefreshTopCells()
    {
        if (columnContainers == null) return;
        int empty = FindEmptySlot();
        for (int i = 0; i < columnContainers.Length; i++)
        {
            Transform col = columnContainers[i]; if (col == null) continue;
            for (int j = 0; j < col.childCount; j++) { CellView v = col.GetChild(j).GetComponent<CellView>(); if (v != null) v.SetInteractable(j == 0 && empty >= 0); }
        }
    }
    private void OnCellClicked(CellView view)
    {
        if (view == null || view.Data == null || boardData == null) return;
        int column = -1;
        for (int i = 0; i < columnContainers.Length; i++) if (view.transform.parent == columnContainers[i]) { column = i; break; }
        if (column < 0 || view.transform.GetSiblingIndex() != 0) return;
        int slot = FindEmptySlot(); if (slot < 0) { Debug.Log("Queue đầy"); return; }
        List<CellData> list = boardData.columns[column].cells;
        if (list == null || list.Count == 0) return;
        list.RemoveAt(0);
        Transform target = queueSlots[slot]; view.transform.SetParent(target, false);
        RectTransform rt = view.GetComponent<RectTransform>(); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; rt.localScale = Vector3.one;
        view.SetInteractable(false); RefreshTopCells();
        Debug.Log($"[Cell UI] Chọn {view.Data.colorName} ({view.Data.count}) vào Queue slot {slot + 1}");
        if (voxelShooter != null) voxelShooter.ProcessCellQueue(this);
    }
    private int FindEmptySlot() { for (int i = 0; i < MAX_QUEUE_SIZE; i++) if (queueSlots[i] != null && queueSlots[i].childCount == 0) return i; return -1; }
    public CellView GetQueueCell(int index) { if (index < 0 || index >= queueSlots.Length || queueSlots[index] == null || queueSlots[index].childCount == 0) return null; return queueSlots[index].GetChild(0).GetComponent<CellView>(); }
    private Color ColorFor(string n)
    {
        switch ((n ?? "").Trim().ToLowerInvariant())
        {
            case "red": return new Color(0.68f, 0.20f, 0.22f);
            case "dark red": return new Color(0.39f, 0.12f, 0.15f);
            case "yellow": return new Color(0.78f, 0.61f, 0.25f);
            case "green": return new Color(0.25f, 0.52f, 0.32f);
            case "blue": return new Color(0.25f, 0.39f, 0.66f);
            case "cyan": return new Color(0.28f, 0.59f, 0.62f);
            case "white": return new Color(0.82f, 0.81f, 0.76f);
            case "black": return new Color(0.18f, 0.18f, 0.19f);
            case "peach": return new Color(0.77f, 0.55f, 0.44f);
            case "orange": return new Color(0.76f, 0.36f, 0.21f);
            case "purple": return new Color(0.48f, 0.32f, 0.59f);
            case "pink": return new Color(0.72f, 0.35f, 0.49f);
            default: return Color.gray;
        }
    }
}
