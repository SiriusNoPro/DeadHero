using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class TileChanger : MonoBehaviour
{

    public Tilemap wallTileMap;
    public Tilemap floorTileMap;

    public TileBase floor;
    public TileBase wall;
    [SerializeField] private GridMaker gridMaker;
    [SerializeField] private bool keepFloorForEnemyNavigationWhenClosed = false;

    public Vector3Int TilePos1;
    public Vector3Int TilePos2;

    //Changes wall at a specific point to floor using tiles
    public void WallToFloor()
    {
        EnsureGridMaker();
        wallTileMap.SetTile(TilePos1, null);
        wallTileMap.SetTile(TilePos2, null);
        floorTileMap.SetTile(TilePos1, floor);
        floorTileMap.SetTile(TilePos2, floor);
        if (gridMaker != null)
        {
            gridMaker.MarkGridDirty();
        }
    }

    //Changes floor at a specific point to wall using tiles
    public void FloorToWall()
    {
        EnsureGridMaker();
        if (keepFloorForEnemyNavigationWhenClosed)
        {
            floorTileMap.SetTile(TilePos1, floor);
            floorTileMap.SetTile(TilePos2, floor);
        }
        else
        {
            floorTileMap.SetTile(TilePos1, null);
            floorTileMap.SetTile(TilePos2, null);
        }

        wallTileMap.SetTile(TilePos1, wall);
        wallTileMap.SetTile(TilePos2, wall);
        if (gridMaker != null)
        {
            gridMaker.MarkGridDirty();
        }
    }

    public void FloorToBlockingWall()
    {
        EnsureGridMaker();
        floorTileMap.SetTile(TilePos1, null);
        floorTileMap.SetTile(TilePos2, null);
        wallTileMap.SetTile(TilePos1, wall);
        wallTileMap.SetTile(TilePos2, wall);
        if (gridMaker != null)
        {
            gridMaker.MarkGridDirty();
        }
    }

    public void KeepNavigationOpenBehindWall()
    {
        EnsureGridMaker();
        floorTileMap.SetTile(TilePos1, floor);
        floorTileMap.SetTile(TilePos2, floor);
        if (gridMaker != null)
        {
            gridMaker.MarkGridDirty();
        }
    }

    private void EnsureGridMaker()
    {
        if (gridMaker == null)
        {
            gridMaker = FindObjectOfType<GridMaker>();
        }
    }







}
