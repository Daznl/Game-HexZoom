using System.Collections;
using System.Collections.Generic;
using RaceProgression.Compat;
using static MapData;

// Picks which river sprite a river block uses. Returns a sprite key (the Unity field name);
// the Godot renderer maps each key to the same PNG the Unity scene assigned to that field.
public class RiverSpriteManager
{
    public string riverStartSprite = "riverStartSprite";
    public string riverStartSpriteLeft = "riverStartSpriteLeft";
    public string riverStartSpriteUp = "riverStartSpriteUp";
    public string riverStartSpriteRight = "riverStartSpriteRight";

    public string riverEndSprite = "riverEndSprite";
    public string riverEndSpriteLeft = "riverEndSpriteLeft";
    public string riverEndSpriteUp = "riverEndSpriteUp";
    public string riverEndSpriteRight = "riverEndSpriteRight";

    public string riverStraightSprite = "riverStraightSprite";
    public string riverStraightSpriteHorizontal = "riverStraightSpriteHorizontal";

    public string riverBendSprite = "riverBendSprite";
    public string riverBendSpriteDL = "riverBendSpriteDL";
    public string riverBendSpriteLU = "riverBendSpriteLU";
    public string riverBendSpriteUR = "riverBendSpriteUR";

    public string riverTripleSprite = "riverTripleSprite";
    public string riverTripleSprite1 = "riverTripleSprite1";
    public string riverTripleSprite2 = "riverTripleSprite2";
    public string riverTripleSprite3 = "riverTripleSprite3";

    public string riverQuadSprite = "riverQuadSprite";
    public string DetermineSprite(RiverBlockData riverData)
    {
        var dirs = new List<MapData.Direction>(4);
        void AddDir(MapData.Direction d)
        {
            if (d != MapData.Direction.NoDirection && !dirs.Contains(d))
            {
                dirs.Add(d);
            }
        }

        AddDir(riverData.previousRiverDirection);
        AddDir(riverData.nextRiverDirection);
        AddDir(riverData.firstMergeDirection);
        AddDir(riverData.secondMergeDirection);

        if (dirs.Count >= 4)
        {
            return riverQuadSprite;
        }

        if (dirs.Count == 3)
        {
            return RiverMergerDirs(dirs);
        }

        if (dirs.Count == 2)
        {
            return RiverStandard(new RiverBlockData
            {
                previousRiverDirection = dirs[0],
                nextRiverDirection = dirs[1]
            });
        }

        if (dirs.Count == 1)
        {
            if (riverData.previousRiverDirection == MapData.Direction.NoDirection)
            {
                return RiverStart(new RiverBlockData { nextRiverDirection = dirs[0] });
            }
            else if (riverData.nextRiverDirection == MapData.Direction.NoDirection)
            {
                return RiverEnd(new RiverBlockData { previousRiverDirection = dirs[0] });
            }
            else
            {
                return riverData.nextRiverDirection != MapData.Direction.NoDirection
                    ? RiverStart(new RiverBlockData { nextRiverDirection = dirs[0] })
                    : RiverEnd(new RiverBlockData { previousRiverDirection = dirs[0] });
            }
        }

        return null;
    }

    private string RiverMergerDirs(List<MapData.Direction> dirs)
    {
        if (!dirs.Contains(MapData.Direction.right))
        {
            return riverTripleSprite2;
        }
        if (!dirs.Contains(MapData.Direction.left))
        {
            return riverTripleSprite;
        }
        if (!dirs.Contains(MapData.Direction.up))
        {
            return riverTripleSprite3;
        }
        if (!dirs.Contains(MapData.Direction.down))
        {
            return riverTripleSprite1;
        }
        Debug.LogError("merge river sprite error");
        return null;
    }

    public string RiverStart(RiverBlockData riverData)
    {
        string riverSprite;
        if (riverData.nextRiverDirection == MapData.Direction.left)
        {
            riverSprite = riverStartSpriteRight;
        }
        else if (riverData.nextRiverDirection == MapData.Direction.right)
        {
            riverSprite = riverStartSpriteLeft;
        }
        else if (riverData.nextRiverDirection == MapData.Direction.up)
        {
            riverSprite = riverStartSpriteUp;
        }
        else if (riverData.nextRiverDirection == MapData.Direction.down)
        {
            riverSprite = riverStartSprite;
        }
        else
        {
            Debug.LogError("start river sprite error");
            riverSprite = null;
        }
        return riverSprite;
    }

    public string RiverEnd(RiverBlockData riverData)
    {
        string riverSprite;
        if (riverData.previousRiverDirection == MapData.Direction.left)
        {
            riverSprite = riverEndSpriteRight;
        }
        else if (riverData.previousRiverDirection == MapData.Direction.right)
        {
            riverSprite = riverEndSpriteLeft;
        }
        else if (riverData.previousRiverDirection == MapData.Direction.up)
        {
            riverSprite = riverEndSpriteUp;
        }
        else if (riverData.previousRiverDirection == MapData.Direction.down)
        {
            riverSprite = riverEndSprite;
        }
        else
        {
            Debug.LogError("end river sprite error");
            riverSprite = null;
        }
        return riverSprite;
    }

    public string RiverMerger(RiverBlockData riverData)
    {
        var dirs = new List<MapData.Direction>(4);
        void AddDir(MapData.Direction d)
        {
            if (d != MapData.Direction.NoDirection && !dirs.Contains(d))
            {
                dirs.Add(d);
            }
        }
        AddDir(riverData.previousRiverDirection);
        AddDir(riverData.nextRiverDirection);
        AddDir(riverData.firstMergeDirection);
        AddDir(riverData.secondMergeDirection);

        if (dirs.Count == 3)
        {
            return RiverMergerDirs(dirs);
        }
        return DetermineSprite(riverData);
    }

    public string RiverStandard(RiverBlockData riverData)
    {
        string riverSprite;
        if (riverData.previousRiverDirection == MapData.Direction.right && riverData.nextRiverDirection == MapData.Direction.left
        || riverData.previousRiverDirection == MapData.Direction.left && riverData.nextRiverDirection == MapData.Direction.right)
        {
            riverSprite = riverStraightSpriteHorizontal;
        }
        else if (riverData.previousRiverDirection == MapData.Direction.up && riverData.nextRiverDirection == MapData.Direction.down
         || riverData.previousRiverDirection == MapData.Direction.down && riverData.nextRiverDirection == MapData.Direction.up)
        {
            riverSprite = riverStraightSprite;
        }
        //river Bend
        else if (riverData.previousRiverDirection == MapData.Direction.up && riverData.nextRiverDirection == MapData.Direction.right ||
                 riverData.previousRiverDirection == MapData.Direction.right && riverData.nextRiverDirection == MapData.Direction.up)
        {
            riverSprite = riverBendSpriteDL;
            // Debug.Log("up right");
        }
        else if (riverData.previousRiverDirection == MapData.Direction.up && riverData.nextRiverDirection == MapData.Direction.left ||
                 riverData.previousRiverDirection == MapData.Direction.left && riverData.nextRiverDirection == MapData.Direction.up)
        {
            riverSprite = riverBendSpriteLU;
            // Debug.Log("up left");
        }
        else if (riverData.previousRiverDirection == MapData.Direction.down && riverData.nextRiverDirection == MapData.Direction.left ||
                 riverData.previousRiverDirection == MapData.Direction.left && riverData.nextRiverDirection == MapData.Direction.down)
        {
            riverSprite = riverBendSpriteUR;
            //Debug.Log("down left");
        }
        else if (riverData.previousRiverDirection == MapData.Direction.down && riverData.nextRiverDirection == MapData.Direction.right ||
                 riverData.previousRiverDirection == MapData.Direction.right && riverData.nextRiverDirection == MapData.Direction.down)
        {

            riverSprite = riverBendSprite;
            //Debug.Log("down right");
        }
        else
        {
            Debug.LogError("standard river sprite error");
            riverSprite = null;
        }
        return riverSprite;
    }
}
