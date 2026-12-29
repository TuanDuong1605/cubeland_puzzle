
using UnityEngine;

public class LevelManager : MonoBehaviour
{
    public static int CurrentLevel { get; private set; } = 1;
    public static int HighestUnlockedLevel { get; private set; } = 1;

    private const int MaxLevel = 10;
    private const string SaveKey = "CubeLand_HighestLevel";

    private void Awake()
    {
        HighestUnlockedLevel = Mathf.Clamp(
            PlayerPrefs.GetInt(SaveKey, 1), 1, MaxLevel);

        CurrentLevel = Mathf.Clamp(
            CurrentLevel, 1, HighestUnlockedLevel);
    }

    public static int GetMaxLevel()
    {
        return MaxLevel;
    }

    public static void SelectLevel(int level)
    {
        CurrentLevel = Mathf.Clamp(
            level, 1, HighestUnlockedLevel);
    }

    public static bool UnlockNextLevel()
    {
        if (CurrentLevel >= MaxLevel)
            return false;

        int nextLevel = CurrentLevel + 1;

        if (nextLevel > HighestUnlockedLevel)
        {
            HighestUnlockedLevel = nextLevel;
            PlayerPrefs.SetInt(SaveKey, HighestUnlockedLevel);
            PlayerPrefs.Save();
        }

        CurrentLevel = nextLevel;
        return true;
    }

    public static void RestartCurrentLevel()
    {
        // Giữ nguyên màn hiện tại để game khởi tạo lại.
    }

    public static void ResetProgress()
    {
        CurrentLevel = 1;
        HighestUnlockedLevel = 1;
        PlayerPrefs.SetInt(SaveKey, 1);
        PlayerPrefs.Save();
    }
}
