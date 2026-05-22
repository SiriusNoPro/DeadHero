using UnityEngine;

public enum GameDifficulty
{
    Easy = 0,
    Medium = 1,
    Hard = 2
}

public static class GameDifficultySettings
{
    public const string PlayerPrefsKey = "DeadHero.Difficulty";

    public static void Save(GameDifficulty difficulty)
    {
        PlayerPrefs.SetInt(PlayerPrefsKey, (int)difficulty);
        PlayerPrefs.Save();
    }

    public static GameDifficulty Load()
    {
        int value = PlayerPrefs.GetInt(PlayerPrefsKey, (int)GameDifficulty.Hard);
        return (GameDifficulty)Mathf.Clamp(value, (int)GameDifficulty.Easy, (int)GameDifficulty.Hard);
    }

    public static string GetDisplayName(GameDifficulty difficulty)
    {
        switch (difficulty)
        {
            case GameDifficulty.Easy:
                return "Hard";
            case GameDifficulty.Medium:
                return "Harder";
            case GameDifficulty.Hard:
                return "Hardest";
            default:
                return "Hardest";
        }
    }
}
