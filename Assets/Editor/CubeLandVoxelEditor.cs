
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class CubeLandVoxelEditor : EditorWindow
{
    private CubeLandVoxelData data = new CubeLandVoxelData();

    private readonly string[] colors =
    {
        "Red", "Dark Red", "Yellow", "Green",
        "Blue", "Cyan", "White", "Black",
        "Peach", "Orange", "Purple", "Pink"
    };

    private readonly Color[] colorValues =
    {
        new Color(0.95f, 0.12f, 0.12f),
        new Color(0.65f, 0.08f, 0.15f),
        new Color(1f, 0.78f, 0.12f),
        new Color(0.15f, 0.8f, 0.38f),
        new Color(0.12f, 0.48f, 1f),
        Color.cyan,
        Color.white,
        new Color(0.12f, 0.12f, 0.15f),
        new Color(1f, 0.78f, 0.62f),
        new Color(1f, 0.42f, 0.08f),
        new Color(0.62f, 0.25f, 0.85f),
        new Color(1f, 0.35f, 0.68f)
    };

    private int selectedColor;
    private int selectedY;
    private bool eraseMode;
    private Vector2 scroll;

    [MenuItem("Tools/Cube Land/Voxel Editor")]
    public static void Open()
    {
        GetWindow<CubeLandVoxelEditor>("Voxel Editor");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField(
            "CUBE LAND - VOXEL EDITOR",
            EditorStyles.boldLabel
        );

        data.levelName = EditorGUILayout.TextField(
            "Ten level", data.levelName
        );

        EditorGUILayout.LabelField("Kich thuoc mo hinh");

        data.sizeX = Mathf.Clamp(
            EditorGUILayout.IntField("X", data.sizeX), 1, 40
        );
        data.sizeY = Mathf.Clamp(
            EditorGUILayout.IntField("Y", data.sizeY), 1, 40
        );
        data.sizeZ = Mathf.Clamp(
            EditorGUILayout.IntField("Z", data.sizeZ), 1, 40
        );

        selectedY = Mathf.Clamp(
            EditorGUILayout.IntSlider(
                "Lop dang xem (Y)", selectedY, 0, data.sizeY - 1
            ),
            0,
            data.sizeY - 1
        );

        eraseMode = EditorGUILayout.Toggle(
            "Che do xoa khoi", eraseMode
        );

        EditorGUILayout.Space();

        EditorGUILayout.LabelField(
            "Chon mau", EditorStyles.boldLabel
        );

        int columns = 4;

        for (int i = 0; i < colors.Length; i += columns)
        {
            EditorGUILayout.BeginHorizontal();

            for (int j = i;
                 j < Mathf.Min(i + columns, colors.Length);
                 j++)
            {
                Color old = GUI.backgroundColor;
                GUI.backgroundColor = colorValues[j];

                if (GUILayout.Button(
                    colors[j],
                    GUILayout.Height(28),
                    GUILayout.MinWidth(70)))
                {
                    selectedColor = j;
                    eraseMode = false;
                }

                GUI.backgroundColor = old;

                if (selectedColor == j)
                    GUILayout.Label("*", GUILayout.Width(10));
            }

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.Space();

        EditorGUILayout.HelpBox(
            "Chon lop Y, sau do nhap mau vao cac o tren luoi. " +
            "Moi o dai dien cho mot vi tri voxel X-Z.",
            MessageType.Info
        );

        scroll = EditorGUILayout.BeginScrollView(scroll);

        for (int z = data.sizeZ - 1; z >= 0; z--)
        {
            EditorGUILayout.BeginHorizontal();

            for (int x = 0; x < data.sizeX; x++)
            {
                CubeLandVoxelBlock block = FindBlock(
                    x, selectedY, z
                );

                Color old = GUI.backgroundColor;

                GUI.backgroundColor = block == null
                    ? new Color(0.25f, 0.25f, 0.25f)
                    : GetColor(block.colorName);

                string label = block == null
                    ? "+"
                    : "■";

                if (GUILayout.Button(
                    label,
                    GUILayout.Width(24),
                    GUILayout.Height(24)))
                {
                    EditBlock(x, selectedY, z);
                    GUI.changed = true;
                }

                GUI.backgroundColor = old;
            }

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();

        EditorGUILayout.LabelField(
            "So voxel: " + data.blocks.Count
        );

        EditorGUILayout.Space();

        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("Xoa toan bo"))
        {
            if (EditorUtility.DisplayDialog(
                "Xoa mo hinh",
                "Ban co chac muon xoa toan bo voxel?",
                "Xoa",
                "Huy"))
            {
                data.blocks.Clear();
            }
        }

        if (GUILayout.Button("Tao lop day"))
        {
            FillLayer();
        }

        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("Luu JSON"))
            SaveJson();

        if (GUILayout.Button("Mo JSON"))
            LoadJson();

        EditorGUILayout.EndHorizontal();

        if (GUI.changed)
            Repaint();
    }

    private CubeLandVoxelBlock FindBlock(int x, int y, int z)
    {
        return data.blocks.FirstOrDefault(
            b => b.x == x && b.y == y && b.z == z
        );
    }

    private void EditBlock(int x, int y, int z)
    {
        CubeLandVoxelBlock block = FindBlock(x, y, z);

        if (eraseMode)
        {
            if (block != null)
                data.blocks.Remove(block);

            return;
        }

        if (block == null)
        {
            block = new CubeLandVoxelBlock
            {
                x = x,
                y = y,
                z = z,
                colorName = colors[selectedColor]
            };

            data.blocks.Add(block);
        }
        else
        {
            block.colorName = colors[selectedColor];
        }
    }

    private void FillLayer()
    {
        for (int z = 0; z < data.sizeZ; z++)
        {
            for (int x = 0; x < data.sizeX; x++)
            {
                CubeLandVoxelBlock block = FindBlock(
                    x, selectedY, z
                );

                if (block == null)
                {
                    data.blocks.Add(new CubeLandVoxelBlock
                    {
                        x = x,
                        y = selectedY,
                        z = z,
                        colorName = colors[selectedColor]
                    });
                }
                else
                {
                    block.colorName = colors[selectedColor];
                }
            }
        }
    }

    private Color GetColor(string colorName)
    {
        int index = System.Array.IndexOf(colors, colorName);

        return index >= 0 ? colorValues[index] : Color.magenta;
    }

    private void SaveJson()
    {
        string path = EditorUtility.SaveFilePanel(
            "Luu voxel level",
            Application.dataPath + "/Resources/Levels",
            data.levelName,
            "json"
        );

        if (string.IsNullOrEmpty(path))
            return;

        File.WriteAllText(
            path,
            JsonUtility.ToJson(data, true)
        );

        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog(
            "Thanh cong",
            "Da luu voxel level:\n" + path,
            "OK"
        );
    }

    private void LoadJson()
    {
        string path = EditorUtility.OpenFilePanel(
            "Mo voxel level",
            Application.dataPath + "/Resources/Levels",
            "json"
        );

        if (string.IsNullOrEmpty(path))
            return;

        try
        {
            CubeLandVoxelData loaded =
                JsonUtility.FromJson<CubeLandVoxelData>(
                    File.ReadAllText(path)
                );

            if (loaded == null || loaded.blocks == null)
                throw new System.Exception(
                    "JSON khong dung dinh dang voxel."
                );

            data = loaded;

            selectedY = Mathf.Clamp(
                selectedY, 0, data.sizeY - 1
            );

            Repaint();
        }
        catch (System.Exception ex)
        {
            EditorUtility.DisplayDialog(
                "Loi JSON",
                ex.Message,
                "OK"
            );
        }
    }
}
