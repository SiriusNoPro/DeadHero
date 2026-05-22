using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;


public class MenuManager : MonoBehaviour
{
    private Button playButton;
    private Button exitButton;
    private GameObject difficultyMenu;

    void Awake()
    {
        playButton = FindButtonByName("Play");
        exitButton = FindButtonByName("Exit");
        BuildDifficultyMenu();
    }

    //Loads the game
     public void StartGame()
    {
        ShowDifficultyMenu();
    }

    public void StartGameWithDifficulty(int difficultyValue)
    {
        Time.timeScale = 1f;
        GameDifficulty difficulty = (GameDifficulty)Mathf.Clamp(
            difficultyValue,
            (int)GameDifficulty.Easy,
            (int)GameDifficulty.Hard);
        GameDifficultySettings.Save(difficulty);
        SceneManager.LoadScene("MainGame");
    }

    //Closes the game
    public void ExitGame()
    {
        Application.Quit();
    }

    private Button FindButtonByName(string objectName)
    {
        Button[] buttons = FindObjectsOfType<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i].name == objectName)
            {
                return buttons[i];
            }
        }

        return null;
    }

    private void BuildDifficultyMenu()
    {
        if (playButton == null)
        {
            return;
        }

        Transform parent = playButton.transform.parent;
        difficultyMenu = new GameObject("DifficultyMenu", typeof(RectTransform));
        difficultyMenu.transform.SetParent(parent, false);

        RectTransform menuRect = difficultyMenu.GetComponent<RectTransform>();
        menuRect.anchorMin = new Vector2(0.5f, 0.5f);
        menuRect.anchorMax = new Vector2(0.5f, 0.5f);
        menuRect.pivot = new Vector2(0.5f, 0.5f);
        menuRect.anchoredPosition = new Vector2(0f, -120f);
        menuRect.sizeDelta = new Vector2(320f, 260f);

        CreateDifficultyButton(GameDifficulty.Easy, new Vector2(0f, 70f));
        CreateDifficultyButton(GameDifficulty.Medium, new Vector2(0f, 0f));
        CreateDifficultyButton(GameDifficulty.Hard, new Vector2(0f, -70f));

        Button backButton = CreateMenuButton("Back", new Vector2(0f, -135f), "Back");
        if (backButton != null)
        {
            backButton.onClick.AddListener(HideDifficultyMenu);
        }

        difficultyMenu.SetActive(false);
    }

    private void CreateDifficultyButton(GameDifficulty difficulty, Vector2 anchoredPosition)
    {
        Button button = CreateMenuButton(
            GameDifficultySettings.GetDisplayName(difficulty),
            anchoredPosition,
            GameDifficultySettings.GetDisplayName(difficulty));

        if (button == null)
        {
            return;
        }

        int difficultyValue = (int)difficulty;
        button.onClick.AddListener(() => StartGameWithDifficulty(difficultyValue));
    }

    private Button CreateMenuButton(string objectName, Vector2 anchoredPosition, string label)
    {
        if (playButton == null)
        {
            return null;
        }

        Button button = Instantiate(playButton, difficultyMenu.transform);
        button.name = objectName;
        button.onClick = new Button.ButtonClickedEvent();

        RectTransform rectTransform = button.GetComponent<RectTransform>();
        rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchoredPosition = anchoredPosition;
        rectTransform.sizeDelta = new Vector2(276f, 52f);

        TextMeshProUGUI text = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (text != null)
        {
            text.SetText(label);
        }

        return button;
    }

    private void ShowDifficultyMenu()
    {
        if (difficultyMenu == null)
        {
            StartGameWithDifficulty((int)GameDifficulty.Hard);
            return;
        }

        difficultyMenu.SetActive(true);
        if (playButton != null)
        {
            playButton.gameObject.SetActive(false);
        }
        if (exitButton != null)
        {
            exitButton.gameObject.SetActive(false);
        }
    }

    private void HideDifficultyMenu()
    {
        if (difficultyMenu != null)
        {
            difficultyMenu.SetActive(false);
        }
        if (playButton != null)
        {
            playButton.gameObject.SetActive(true);
        }
        if (exitButton != null)
        {
            exitButton.gameObject.SetActive(true);
        }
    }
}
