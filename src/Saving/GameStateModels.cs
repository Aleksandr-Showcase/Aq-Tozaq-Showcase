using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class InventorySlotSaveData
{
    public string itemId = string.Empty;
    public int count = 0;
}

[Serializable]
public class InventoryState
{
    public int wood;
    public int stone;
    public int chiy;
    public int meat;
    public int pelt;
    public int tea;
    public int tenge;
    public int snowflakes;
    public int bagLevelIndex;
    public int bonusBagCapacity;
    public int selectedQuickSlot;
    public bool slotsInitialized;
    public List<InventorySlotSaveData> slots = new List<InventorySlotSaveData>();
    public List<string> purchasedItemIds = new List<string>();

    public void EnsureInitialized()
    {
        if (purchasedItemIds == null)
        {
            purchasedItemIds = new List<string>();
        }

        if (slots == null)
        {
            slots = new List<InventorySlotSaveData>();
        }
    }
}

[Serializable]
public class PlayerState
{
    public string lastSceneName = string.Empty;
    public Vector3 worldPosition;
    public bool hasSpawnedInSlice;
}

[Serializable]
public class SurvivalState
{
    public float warmth = 68f;
    public float hunger = 100f;
    public float stamina = 100f;
    public bool initialized;
}

[Serializable]
public class AulState
{
    public bool campfireBuilt;
    public int campfireLevel;
    public float campfireFuel;
    public int heat = 12;
    public int safety = 5;
    public int morale = 20;
    public int population = 1;
    public int housedPopulation;
    public bool campfireStabilized;
    public bool campfireRingBuilt;
    public bool firstYurtBuilt;
    public bool firstWorkerJoined;
    public bool verticalSliceCompleted;
}

[Serializable]
public class WorldState
{
    public List<string> completedBuildIds = new List<string>();

    public void EnsureInitialized()
    {
        if (completedBuildIds == null)
        {
            completedBuildIds = new List<string>();
        }
    }
}

[Serializable]
public class TutorialState
{
    public string activeObjectiveId = "slice.collect_wood";
    public bool rewardedFirstWood;
    public bool rewardedFirstChiy;
    public bool rewardedCampfireBuilt;
    public bool rewardedCampfireStabilized;
    public bool rewardedCampfireRing;
    public bool rewardedFirstYurt;
    public bool rewardedWorkerJoined;
}

[Serializable]
public class MetaProgressionState
{
    public int clanReputation;
    public int sessionsPlayed;
}

[Serializable]
public class BuildingSaveData
{
    public string buildId;
    public bool completed;
}

[Serializable]
public class NpcSaveData
{
    public string npcId;
    public bool recruited;
}

[Serializable]
public class ResourceNodeSaveData
{
    public string nodeId;
    public bool depleted;
}

[Serializable]
public class ContractProgressData
{
    public string contractId;
    public int progress;
    public bool completed;
}

[Serializable]
public class QuestProgressSaveData
{
    public string questId = string.Empty;
    public int currentCount = 0;
    public bool isClaimed = false;
}
