using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameOver : MonoBehaviour
{

    // Quit the game
    public void ExitGame()
    {
        Time.timeScale = 1;
        Application.Quit();
    }

    // Restart the game and unpause world
    public void RestartGame()
    {
        Time.timeScale = 1;
        if (GameDirector.Instance != null)
        {
            GameDirector.Instance.ResetRun();
            gameObject.SetActive(false);
            return;
        }

        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
    }
}
