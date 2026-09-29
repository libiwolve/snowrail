using System.Collections;
using System.Collections.Generic;
using UnityEngine;
[CreateAssetMenu(menuName ="TileGen/GenerationSettings")]
public class HexTileGenerationSettings : ScriptableObject
{
    public enum TileType
    {
        Standerd,
        Grass,
        Snow,
    }

    public GameObject Stardard;
    public GameObject Grass;
    public GameObject Snow;

    public GameObject GetTile(TileType tileType)
    {
        switch (tileType)
        {
            case TileType.Standerd:
                return Stardard;
            case TileType.Grass:
                return Grass;
            case TileType.Snow:
                return Snow;
        }
        return null;
    }

}
