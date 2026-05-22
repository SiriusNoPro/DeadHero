using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TutTrigger : MonoBehaviour
{
    public TutorialDialogue tutorialDialogue;
    [SerializeField] private bool useDefaultTutorialText = true;

    public void Start()
    {
        //Triggers dialogue on start
        if (tutorialDialogue == null)
        {
            tutorialDialogue = new TutorialDialogue();
        }

        if (useDefaultTutorialText || tutorialDialogue.sentences == null || tutorialDialogue.sentences.Length == 0)
        {
            tutorialDialogue.sentences = BuildDefaultSentences();
        }

        DialogueHandler dialogueHandler = FindObjectOfType<DialogueHandler>();
        if (dialogueHandler != null)
        {
            dialogueHandler.StartDialogue(tutorialDialogue);
        }
    }

    private string[] BuildDefaultSentences()
    {
        GameDifficulty difficulty = GameDifficultySettings.Load();

        switch (difficulty)
        {
            case GameDifficulty.Easy:
                return new[]
                {
                    "Collect 5 keys. The lever paths are already open in this mode.",
                    "Look directly at any Wraith to freeze it. Look away and it will move again.",
                    "Red Gem(Speed): collect 2 to unlock sprint with Shift.",
                    "Blue Gem(Teleport): collect 2 to unlock Q teleport through one wall.",
                    "Stun gems freeze all enemies for 5 seconds. Watch the stun timer at the top-right."
                };

            case GameDifficulty.Medium:
                return new[]
                {
                    "Collect 7 keys. Some lever paths are still locked.",
                    "Look directly at any Wraith to freeze it. Look away and it will move again.",
                    "Red Gem(Speed): collect 2 to unlock sprint with Shift.",
                    "Blue Gem(Teleport): collect 2 to unlock Q teleport through one wall.",
                    "Stun gems freeze all enemies for 5 seconds. Watch the stun timer at the top-right."
                };

            case GameDifficulty.Hard:
            default:
                return new[]
                {
                    "Collect 10 keys. Only one key appears at a time.",
                    "Look directly at any Wraith to freeze it. Look away and it will move again.",
                    "Red Gem(Speed): collect 3 to unlock sprint with Shift.",
                    "Blue Gem(Teleport): collect 3 to unlock Q teleport through one wall.",
                    "Stun gems freeze all enemies for 5 seconds. Watch the stun timer at the top-right.",
                    "Teleport cooldown also appears at the top-right after teleport is unlocked."
                };
        }
    }


}
