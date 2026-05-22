using UnityEngine;

public class DoorHandler : MonoBehaviour
{
    public GameObject player;
    [SerializeField] public CollectionHandler collectionHandler;
    [SerializeField] public int itemNum;
    [SerializeField] private bool alwaysRequireAllKeys;
    private bool isSubscribed;

    public int RequiredKeys => itemNum;
    public bool AlwaysRequireAllKeys => alwaysRequireAllKeys;

    void Start()
    {
        if (player != null)
        {
            collectionHandler = player.GetComponent<CollectionHandler>();
        }
        SubscribeToCollectionChanges();
        RefreshDoorState();
    }

    void OnEnable()
    {
        SubscribeToCollectionChanges();
        RefreshDoorState();
    }

    void Update()
    {
        if (collectionHandler == null && player != null)
        {
            collectionHandler = player.GetComponent<CollectionHandler>();
            SubscribeToCollectionChanges();
        }

        if (gameObject.activeSelf)
        {
            RefreshDoorState();
        }
    }

    void OnDisable()
    {
        UnsubscribeFromCollectionChanges();
    }

    private void SubscribeToCollectionChanges()
    {
        if (collectionHandler == null || isSubscribed)
        {
            return;
        }

        collectionHandler.CollectionCountChanged += HandleCollectionCountChanged;
        isSubscribed = true;
    }

    private void UnsubscribeFromCollectionChanges()
    {
        if (collectionHandler == null || !isSubscribed)
        {
            return;
        }

        collectionHandler.CollectionCountChanged -= HandleCollectionCountChanged;
        isSubscribed = false;
    }

    private void HandleCollectionCountChanged(int _)
    {
        RefreshDoorState();
    }

    private void RefreshDoorState()
    {
        if (collectionHandler == null)
        {
            return;
        }

        int requiredKeys = alwaysRequireAllKeys ? collectionHandler.TotalKeys : itemNum;
        if (collectionHandler.numOfCollections >= requiredKeys)
        {
            gameObject.SetActive(false);
        }
    }

    public void SetRequiredKeys(int requiredKeys)
    {
        if (alwaysRequireAllKeys)
        {
            itemNum = collectionHandler != null ? collectionHandler.TotalKeys : Mathf.Max(1, itemNum);
            RefreshDoorState();
            return;
        }

        itemNum = Mathf.Max(1, requiredKeys);
        RefreshDoorState();
    }
}
