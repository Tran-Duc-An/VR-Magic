using System;
using System.Collections.Generic;
using UnityEngine;

namespace LHAN.Dungeon
{
    public enum RoomType { Spawn, Combat, Champion, Chest, Shop, Special, Portal, Boss }
    public enum Dir { North = 0, East = 1, South = 2, West = 3 }
    public enum RoomSize { Small, Normal, Boss }
    public enum DoorState { Open, WaveLocked, Walled }

    [Serializable]
    public sealed class RoomNode
    {
        public int Id;
        public RoomType Type;
        public Vector2Int Cell;
        public int Depth;
        public bool OnMainPath;
        public readonly bool[] Door = new bool[4];
        public string TemplateId;
        public int Rotation;
        public bool Mirror;
        public string EventId;
    }

    [Serializable]
    public sealed class FloorPlan
    {
        public int Seed;
        public int FloorIndex;
        public bool UsedFallback;
        public List<RoomNode> Rooms = new List<RoomNode>();
        public List<(int a, int b)> Edges = new List<(int a, int b)>();
        public RoomNode Spawn;
        public RoomNode Exit;
    }

}
