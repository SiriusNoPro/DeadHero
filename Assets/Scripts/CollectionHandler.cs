using System;
using TMPro;
using UnityEngine;

public class CollectionHandler : MonoBehaviour
{
    public int numOfCollections = 0;
    public GridMaker gridHandler;
    public TextMeshProUGUI textMesh;
    [SerializeField] private bool allItemsCollected;
    [SerializeField] private int totalKeys = 10;

    public event Action<int> CollectionCountChanged;
    public int TotalKeys => totalKeys;

    void Start()
    {
        RefreshUi();
    }

    public void SetTotalKeys(int keyCount)
    {
        totalKeys = Mathf.Max(1, keyCount);
        RefreshUi();
    }

    public void RegisterCollection()
    {
        if (numOfCollections >= totalKeys)
        {
            return;
        }

        numOfCollections += 1;
        allItemsCollected = numOfCollections >= totalKeys;
        RefreshUi();
        CollectionCountChanged?.Invoke(numOfCollections);
    }

    public void ForceCollectionCount(int count)
    {
        numOfCollections = Mathf.Clamp(count, 0, totalKeys);
        allItemsCollected = numOfCollections >= totalKeys;
        RefreshUi();
        CollectionCountChanged?.Invoke(numOfCollections);
    }

    private void RefreshUi()
    {
        if (textMesh != null)
        {
            textMesh.SetText("Keys Collected: " + numOfCollections + "/" + totalKeys);
        }
    }
}
