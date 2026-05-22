using UnityEngine;

public class ItemHandler : MonoBehaviour
{
    public GameObject player;
    public AudioSource collectSound;
    [SerializeField] public CollectionHandler collectionHandler;
    [SerializeField] private CollectibleKind collectibleKind = CollectibleKind.Key;
    [SerializeField] private GemType gemType = GemType.RedSpeed;

    public CollectibleKind CollectibleKind => collectibleKind;
    public GemType GemType => gemType;

    void Start()
    {
        if (player != null && collectionHandler == null)
        {
            collectionHandler = player.GetComponent<CollectionHandler>();
        }
    }

    public void Initialize(GameObject playerObject, CollectionHandler handler)
    {
        player = playerObject;
        collectionHandler = handler;
    }

    public void SetCollectedState(bool isCollected)
    {
        gameObject.SetActive(!isCollected);
    }

    public void ConfigureCollectible(CollectibleKind kind, GemType type)
    {
        collectibleKind = kind;
        gemType = type;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player") || collectionHandler == null)
        {
            return;
        }

        if (collectSound != null)
        {
            collectSound.Play();
        }

        if (GameDirector.Instance != null)
        {
            GameDirector.Instance.HandleCollectibleCollected(this);
            return;
        }
        else if (collectibleKind == CollectibleKind.Key)
        {
            collectionHandler.RegisterCollection();
        }

        gameObject.SetActive(false);
    }
}
