
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class CubeLandVoxelData
{
    public string levelName = "Voxel_Level_01";

    public int sizeX = 10;
    public int sizeY = 10;
    public int sizeZ = 10;

    public List<CubeLandVoxelBlock> blocks =
        new List<CubeLandVoxelBlock>();
}

[Serializable]
public class CubeLandVoxelBlock
{
    public int x;
    public int y;
    public int z;

    // Luu ten mau de Editor va Gameplay dung chung.
    public string colorName = "Red";
}
