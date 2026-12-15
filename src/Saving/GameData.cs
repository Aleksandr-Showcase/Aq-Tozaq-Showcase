using System;
using System.Collections.Generic;

[Serializable]
public class GameData
{
    public const int CurrentSchemaVersion = 2;

    public int schemaVersion = CurrentSchemaVersion;
    public string saveId = string.Empty;
    public string saveName = string.Empty;
    public string createdAtUtc = string.Empty;
    public string lastSaveDate = string.Empty;
    public string locationName = "Зимнее стойбище";
    public float playTimeSeconds = 0f;
    public int progressPercent = 0;

    // Legacy flat fields are preserved for old saves and existing scene serialization.
    public int wood;
    public int stone;
    public int chiy;
    public int meat;
    public int tenge;
    public int snowflakes;
    public int bagLevelIndex;
    public List<string> purchasedItemIds = new List<string>();

    public InventoryState inventory = new InventoryState();
    public PlayerState player = new PlayerState();
    public SurvivalState survival = new SurvivalState();
    public AulState aul = new AulState();
    public WorldState world = new WorldState();
    public TutorialState tutorial = new TutorialState();
    public MetaProgressionState meta = new MetaProgressionState();
    public List<QuestProgressSaveData> quests = new List<QuestProgressSaveData>();

    public GameData()
    {
        ResetForNewGame();
    }

    public void ResetForNewGame()
    {
        schemaVersion = CurrentSchemaVersion;
        saveId = Guid.NewGuid().ToString("N");
        createdAtUtc = DateTime.UtcNow.ToString("O");
        lastSaveDate = string.Empty;
        locationName = "Зимнее стойбище";
        playTimeSeconds = 0f;
        progressPercent = 0;

        inventory = new InventoryState();
        player = new PlayerState();
        survival = new SurvivalState();
        aul = new AulState();
        world = new WorldState();
        tutorial = new TutorialState();
        meta = new MetaProgressionState();
        quests = new List<QuestProgressSaveData>();

        wood = 0;
        stone = 0;
        chiy = 0;
        meat = 0;
        tenge = 0;
        snowflakes = 0;
        bagLevelIndex = 0;
        purchasedItemIds = new List<string>();

        SyncLegacyFieldsFromInventory();
        EnsureInitialized();
    }

    public int ComputeProgressPercent()
    {
        EnsureInitialized();
        int score = 0;
        if (aul.campfireBuilt) score += 15;
        if (aul.campfireStabilized) score += 15;
        if (aul.campfireRingBuilt) score += 15;
        if (aul.firstYurtBuilt) score += 20;
        if (aul.firstWorkerJoined) score += 15;
        if (aul.verticalSliceCompleted) score += 20;
        int computed = Math.Max(progressPercent, Math.Min(100, score));
        return computed;
    }

    public void EnsureInitialized()
    {
        if (string.IsNullOrEmpty(saveId))
        {
            saveId = Guid.NewGuid().ToString("N");
        }

        if (string.IsNullOrEmpty(createdAtUtc))
        {
            createdAtUtc = DateTime.UtcNow.ToString("O");
        }

        if (inventory == null)
        {
            inventory = new InventoryState();
        }

        if (player == null)
        {
            player = new PlayerState();
        }

        if (survival == null)
        {
            survival = new SurvivalState();
        }

        if (aul == null)
        {
            aul = new AulState();
        }

        if (world == null)
        {
            world = new WorldState();
        }

        if (tutorial == null)
        {
            tutorial = new TutorialState();
        }

        if (meta == null)
        {
            meta = new MetaProgressionState();
        }

        if (purchasedItemIds == null)
        {
            purchasedItemIds = new List<string>();
        }

        if (quests == null)
        {
            quests = new List<QuestProgressSaveData>();
        }

        inventory.EnsureInitialized();
        world.EnsureInitialized();
    }

    public void MigrateLegacyIfNeeded()
    {
        EnsureInitialized();

        bool hasLegacyPayload =
            wood > 0 ||
            stone > 0 ||
            chiy > 0 ||
            meat > 0 ||
            tenge > 0 ||
            snowflakes > 0 ||
            bagLevelIndex > 0 ||
            (purchasedItemIds != null && purchasedItemIds.Count > 0);

        if (schemaVersion < CurrentSchemaVersion || hasLegacyPayload)
        {
            inventory.wood = MaxValue(inventory.wood, wood);
            inventory.stone = MaxValue(inventory.stone, stone);
            inventory.chiy = MaxValue(inventory.chiy, chiy);
            inventory.meat = MaxValue(inventory.meat, meat);
            inventory.tenge = MaxValue(inventory.tenge, tenge);
            inventory.snowflakes = MaxValue(inventory.snowflakes, snowflakes);
            inventory.bagLevelIndex = MaxValue(inventory.bagLevelIndex, bagLevelIndex);

            if ((inventory.purchasedItemIds == null || inventory.purchasedItemIds.Count == 0) &&
                purchasedItemIds != null &&
                purchasedItemIds.Count > 0)
            {
                inventory.purchasedItemIds = new List<string>(purchasedItemIds);
            }
        }

        SyncLegacyFieldsFromInventory();
        schemaVersion = CurrentSchemaVersion;
    }

    public void SyncLegacyFieldsFromInventory()
    {
        EnsureInitialized();

        wood = inventory.wood;
        stone = inventory.stone;
        chiy = inventory.chiy;
        meat = inventory.meat;
        tenge = inventory.tenge;
        snowflakes = inventory.snowflakes;
        bagLevelIndex = inventory.bagLevelIndex;
        purchasedItemIds = new List<string>(inventory.purchasedItemIds);
    }

    private int MaxValue(int current, int legacy)
    {
        return current > legacy ? current : legacy;
    }
}
