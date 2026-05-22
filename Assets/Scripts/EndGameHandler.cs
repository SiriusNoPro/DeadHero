using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EndGameHandler : MonoBehaviour
{
    public GameObject player;
    public PlayerMechanics playerMechanics;
    public bool playerEntered = false;

    void OnTriggerEnter2D(Collider2D collision) 
    {
        if (playerEntered || !collision.CompareTag("Player"))
        {
            return;
        }

        CollectionHandler playerCollection = player != null ? player.GetComponent<CollectionHandler>() : null;
        if (playerCollection == null || playerCollection.numOfCollections < playerCollection.TotalKeys)
        {
            return;
        }

        playerMechanics.endTriggerActive = true;
        playerEntered = true;
        playerMechanics.ShowEndingScreen();
    }

    void Update()
    {
        if (playerMechanics.endTriggerActive)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Application.Quit();
            }
        }
    }
}
