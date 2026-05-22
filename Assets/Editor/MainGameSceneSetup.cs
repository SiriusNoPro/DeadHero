using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MainGameSceneSetup
{
    private const string ScenePath = "Assets/Scenes/MainGame.unity";

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.delayCall += TrySetup;
    }

    private static void TrySetup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
        {
            return;
        }

        if (!System.IO.File.Exists(ScenePath))
        {
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        bool dirty = false;

        GameObject enemy = GameObject.Find("Enemy");
        if (enemy != null)
        {
            dirty |= GameObjectUtility.RemoveMonoBehavioursWithMissingScript(enemy) > 0;

            EnemyVisualController visualController = enemy.GetComponent<EnemyVisualController>();
            if (visualController == null)
            {
                visualController = enemy.AddComponent<EnemyVisualController>();
                dirty = true;
            }
        }

        GridMaker gridMaker = Object.FindObjectOfType<GridMaker>();
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (gridMaker != null)
        {
            if (gridMaker.player != player)
            {
                gridMaker.player = player;
                dirty = true;
            }

            if (gridMaker.enemy != enemy)
            {
                gridMaker.enemy = enemy;
                dirty = true;
            }
        }

        if (player != null)
        {
            CollectionHandler collectionHandler = player.GetComponent<CollectionHandler>();
            if (collectionHandler != null)
            {
                TextMeshProUGUI keyText = FindKeysText();
                if (collectionHandler.textMesh != keyText)
                {
                    collectionHandler.textMesh = keyText;
                    dirty = true;
                }

                if (collectionHandler.gridHandler != gridMaker)
                {
                    collectionHandler.gridHandler = gridMaker;
                    dirty = true;
                }
            }
        }

        ScreenShake screenShake = Object.FindObjectOfType<ScreenShake>();
        if (screenShake != null)
        {
            SerializedObject shakeObject = new SerializedObject(screenShake);
            SerializedProperty playerProperty = shakeObject.FindProperty("player");
            if (playerProperty != null && playerProperty.objectReferenceValue != player)
            {
                playerProperty.objectReferenceValue = player;
                shakeObject.ApplyModifiedPropertiesWithoutUndo();
                dirty = true;
            }
        }

        if (dirty)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    private static TextMeshProUGUI FindKeysText()
    {
        foreach (TextMeshProUGUI text in Object.FindObjectsOfType<TextMeshProUGUI>(true))
        {
            if (text.name == "Keys")
            {
                return text;
            }
        }

        return null;
    }
}
