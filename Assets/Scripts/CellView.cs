using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class CellView : MonoBehaviour
{
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text countText;
    [SerializeField] private Button button;
    private CellData cellData;
    private Action<CellView> onClick;
    public CellData Data => cellData;

    private void Awake() { CacheReferences(); }
    private void CacheReferences()
    {
        if (background == null) background = GetComponent<Image>();
        if (button == null) button = GetComponent<Button>();
        if (countText == null) countText = GetComponentInChildren<TMP_Text>(true);
    }

    public void Setup(CellData data, Color color, Action<CellView> clickCallback, bool interactable)
    {
        CacheReferences();
        if (data == null) { Debug.LogError("CellData null"); return; }
        cellData = data; cellData.count = Mathf.Clamp(cellData.count, 0, 100); onClick = clickCallback;
        if (background != null) background.color = color;
        RefreshCount();
        if (button != null) { button.interactable = interactable; button.onClick.RemoveAllListeners(); button.onClick.AddListener(() => onClick?.Invoke(this)); }
        else Debug.LogError("CellView cần Button component");
    }
    public void SetInteractable(bool value) { CacheReferences(); if (button != null) button.interactable = value; }
    public void ConsumeAmmo(int amount = 1) { if (cellData == null || amount <= 0) return; cellData.count = Mathf.Max(0, cellData.count - amount); RefreshCount(); }
    private void RefreshCount() { CacheReferences(); if (countText != null && cellData != null) countText.text = cellData.count.ToString(); }
}
