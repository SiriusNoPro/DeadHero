using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class LeverHandler : MonoBehaviour
{

    public Sprite BlueleverActive;
    public Sprite RedleverActive;
    public Sprite YellowleverActive;
    public Sprite BlueleverInactive;
    public Sprite RedleverInactive;
    public Sprite YellowleverInactive;

    public bool blue = false;
    public bool red = false;
    public bool yellow = false;

    public GameObject lever;
    public GameObject player;

    public float interactionDistance = 2.0f;

    public bool leverActive = false;

    public TileChanger tileChanger;
    [SerializeField] private Vector3 labelOffset = new Vector3(0f, 1.2f, 0f);
    [SerializeField] private Color lockedLabelColor = new Color(0.95f, 0.3f, 0.3f, 1f);
    [SerializeField] private Color unlockedLabelColor = new Color(0.3f, 1f, 0.45f, 1f);

    private CollectionHandler collectionHandler;
    private TextMesh requirementLabel;
    private int requiredKeys = 5;
    private bool initialized;

    public int RequiredKeys => requiredKeys;


    //Compare tag to determine which lever is being activated
    public void Start()
    {
        Initialize();
    }

    private void Initialize()
    {
        if (player != null)
        {
            collectionHandler = player.GetComponent<CollectionHandler>();
        }

        blue = false;
        red = false;
        yellow = false;

        if (lever.CompareTag("BlueLever"))
        {
            blue = true;
        }
        else if (lever.CompareTag("RedLever"))
        {
            red = true;
        }
        else if (lever.CompareTag("YellowLever"))
        {
            yellow = true;
        }

        EnsureRequirementLabel();
        RefreshRequirementLabel();
        initialized = true;
    }

    public void Update()
    {
        RefreshRequirementLabel();

        //If user is close to lever, when pressed E sprite should change
        Vector3 leverPosition = lever.transform.position;
        Vector3 playerPosition = player.transform.position;
        float distance = Vector3.Distance(playerPosition, leverPosition);

        //Get Audio source
        AudioSource audioSource = GetComponent<AudioSource>();

        if (distance < interactionDistance)
        {
            if (Input.GetKeyDown(KeyCode.E))
            {
                if (collectionHandler == null || collectionHandler.numOfCollections < requiredKeys)
                {
                    return;
                }

                //Play sound
                audioSource.Play();

                if (!leverActive)
                {
                    if (blue)
                    {
                        lever.GetComponent<SpriteRenderer>().sprite = BlueleverActive;
                    }
                    else if (red)
                    {
                        lever.GetComponent<SpriteRenderer>().sprite = RedleverActive;
                    }
                    else if (yellow)
                    {
                        lever.GetComponent<SpriteRenderer>().sprite = YellowleverActive;
                    }

                    leverActive = true;

                    //Replace tiles
                    tileChanger.WallToFloor();



                }
                else
                {
                    if (blue)
                    {
                        lever.GetComponent<SpriteRenderer>().sprite = BlueleverInactive;
                    }
                    else if (red)
                    {
                        lever.GetComponent<SpriteRenderer>().sprite = RedleverInactive;
                    }
                    else if (yellow)
                    {
                        lever.GetComponent<SpriteRenderer>().sprite = YellowleverInactive;
                    }
                    leverActive = false;


                    //Replace tiles
                    tileChanger.FloorToBlockingWall();

                }





            }
        }
    }

    public void ResetLeverState()
    {
        EnsureInitialized();
        leverActive = false;

        if (blue)
        {
            lever.GetComponent<SpriteRenderer>().sprite = BlueleverInactive;
        }
        else if (red)
        {
            lever.GetComponent<SpriteRenderer>().sprite = RedleverInactive;
        }
        else if (yellow)
        {
            lever.GetComponent<SpriteRenderer>().sprite = YellowleverInactive;
        }

        tileChanger.FloorToBlockingWall();
        RefreshRequirementLabel();
    }

    public void OpenPathAndDisableLever()
    {
        EnsureInitialized();
        leverActive = true;

        if (blue)
        {
            lever.GetComponent<SpriteRenderer>().sprite = BlueleverActive;
        }
        else if (red)
        {
            lever.GetComponent<SpriteRenderer>().sprite = RedleverActive;
        }
        else if (yellow)
        {
            lever.GetComponent<SpriteRenderer>().sprite = YellowleverActive;
        }

        tileChanger.WallToFloor();
        gameObject.SetActive(false);
    }

    public void EnableLever()
    {
        EnsureInitialized();
        gameObject.SetActive(true);
        if (!leverActive && tileChanger != null)
        {
            tileChanger.FloorToBlockingWall();
        }

        RefreshRequirementLabel();
    }

    public void SetRequiredKeys(int value)
    {
        requiredKeys = Mathf.Max(1, value);
        RefreshRequirementLabel();
    }

    private void EnsureRequirementLabel()
    {
        Transform existing = transform.Find("LeverRequirementLabel");
        if (existing != null)
        {
            requirementLabel = existing.GetComponent<TextMesh>();
            return;
        }

        GameObject labelObject = new GameObject("LeverRequirementLabel");
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = labelOffset;
        labelObject.transform.localRotation = Quaternion.identity;
        labelObject.transform.localScale = Vector3.one * 0.45f;

        requirementLabel = labelObject.AddComponent<TextMesh>();
        requirementLabel.fontSize = 64;
        requirementLabel.characterSize = 0.09f;
        requirementLabel.anchor = TextAnchor.MiddleCenter;
        requirementLabel.alignment = TextAlignment.Center;
        requirementLabel.color = lockedLabelColor;

        MeshRenderer renderer = labelObject.GetComponent<MeshRenderer>();
        renderer.sortingOrder = 50;
    }

    private void EnsureInitialized()
    {
        if (!initialized)
        {
            Initialize();
        }
    }

    private void RefreshRequirementLabel()
    {
        if (requirementLabel == null || collectionHandler == null)
        {
            return;
        }

        requirementLabel.text = collectionHandler.numOfCollections + "/" + requiredKeys;
        requirementLabel.color = collectionHandler.numOfCollections >= requiredKeys
            ? unlockedLabelColor
            : lockedLabelColor;
    }

    
}
