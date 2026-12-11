using UnityEngine;

public static class LevelProgress
{
    private const string UnlockedKeyPrefix = "OrgaNice_LevelUnlocked_";
    private const string StarsKeyPrefix = "OrgaNice_LevelStars_";

    public static bool IsLevelUnlocked(int levelNumber)
    {
        if (levelNumber <= 1) return true;
        return PlayerPrefs.GetInt(UnlockedKeyPrefix + levelNumber, 0) == 1;
    }

    public static int GetLevelStars(int levelNumber)
    {
        return Mathf.Clamp(PlayerPrefs.GetInt(StarsKeyPrefix + levelNumber, 0), 0, 3);
    }

    /// <summary>
    /// Call this when the player finishes a level (e.g., walking out the Exit Door).
    /// Saves their best star count and unlocks the next level.
    /// </summary>
    public static void CompleteLevel(int levelNumber, int starsEarned)
    {
        int clampedStars = Mathf.Clamp(starsEarned, 0, 3);
        int previousBest = GetLevelStars(levelNumber);

        if (clampedStars > previousBest)
        {
            PlayerPrefs.SetInt(StarsKeyPrefix + levelNumber, clampedStars);
        }

        // Unlock the next level (up to Level 4)
        int nextLevel = levelNumber + 1;
        if (nextLevel <= 4)
        {
            PlayerPrefs.SetInt(UnlockedKeyPrefix + nextLevel, 1);
        }

        PlayerPrefs.Save();
    }

    public static void ResetAllProgress()
    {
        for (int i = 1; i <= 4; i++)
        {
            PlayerPrefs.DeleteKey(UnlockedKeyPrefix + i);
            PlayerPrefs.DeleteKey(StarsKeyPrefix + i);
        }
        PlayerPrefs.Save();
    }
}