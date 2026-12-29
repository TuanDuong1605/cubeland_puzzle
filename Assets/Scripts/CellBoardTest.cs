
using UnityEngine;

public class CellBoardTest : MonoBehaviour
{
    [SerializeField] private CellBoardUI cellBoardUI;

    private void Start()
    {
        CellBoardData data = new CellBoardData();

        data.levelName = "Level_Test";
        data.difficulty = 1;
        data.columnCount = 3;

        // Cột 1
        CellColumnData column1 = new CellColumnData();
        column1.cells.Add(new CellData { colorName = "Red", count = 10 });
        column1.cells.Add(new CellData { colorName = "Blue", count = 8 });
        data.columns.Add(column1);

        // Cột 2
        CellColumnData column2 = new CellColumnData();
        column2.cells.Add(new CellData { colorName = "Yellow", count = 12 });
        column2.cells.Add(new CellData { colorName = "Red", count = 6 });
        data.columns.Add(column2);

        // Cột 3
        CellColumnData column3 = new CellColumnData();
        column3.cells.Add(new CellData { colorName = "Green", count = 9 });
        data.columns.Add(column3);

        cellBoardUI.BuildBoard(data);
    }
}
