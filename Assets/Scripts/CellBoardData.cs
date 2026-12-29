
using System;
using System.Collections.Generic;

[Serializable]
public class CellBoardData
{
    public string levelName = "Level_01";
    public int difficulty = 1;
    public int columnCount = 3;

    public List<CellColumnData> columns = new List<CellColumnData>();
}

[Serializable]
public class CellColumnData
{
    public string columnName = "Column";
    public List<CellData> cells = new List<CellData>();     
}

[Serializable]
public class CellData
{
    public string colorName = "Red";
    public int count = 10;
}
