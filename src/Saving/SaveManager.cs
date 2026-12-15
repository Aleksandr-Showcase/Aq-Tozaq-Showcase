using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class CampfireUiSettings
{
    [Header("Layout")]
    public Vector2 panelAnchor = new Vector2(1f, 0f);
    public Vector2 panelPivot = new Vector2(1f, 0f);
    public Vector2 panelAnchoredPosition = new Vector2(-24f, 24f);
    public Vector2 panelSize = new Vector2(580f, 250f);
    public int sortingOrder = 220;
    public Vector2 titleAnchoredPosition = new Vector2(20f, -18f);
    public Vector2 titleSize = new Vector2(540f, 44f);
    public Vector2 statusAnchoredPosition = new Vector2(20f, -68f);
    public Vector2 statusSize = new Vector2(540f, 70f);
    public Vector2 fuelButtonAnchoredPosition = new Vector2(20f, -150f);
    public Vector2 upgradeButtonAnchoredPosition = new Vector2(20f, -198f);
    public Vector2 buttonSize = new Vector2(540f, 40f);
    public Vector2 fuelIconAnchoredPosition = new Vector2(26f, -20f);
    public Vector2 upgradeIconAnchoredPosition = new Vector2(26f, -20f);
    public Vector2 iconSize = new Vector2(28f, 28f);

    [Header("Sprites")]
    public Sprite panelBackgroundSprite;
    public Sprite fuelButtonBackgroundSprite;
    public Sprite upgradeButtonBackgroundSprite;
    public Sprite fuelButtonSprite;
    public Sprite upgradeButtonSprite;
}

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }
    public static event Action<int> OnSaveSlotLoaded;
    public static event Action<int> OnNewGameStarted;

    [SerializeField] private string fileName = "save_0.json";
    public CampfireUiSettings campfireUi = new CampfireUiSettings();

    private string savePath;

    public GameData currentGameData;
    public int currentSlot;

    private bool hasActiveSession = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Загружаем последнее существующее сохранение, но НЕ создаём пустой save_0.json до старта игры
        if (HasAnySave())
        {
            currentSlot = GetLatestSaveSlot();
            fileName = $"save_{currentSlot}.json";
            RefreshSavePath();
            LoadGame();
        }
        else
        {
            currentSlot = 0;
            fileName = "save_0.json";
            RefreshSavePath();
            currentGameData = new GameData();
        }

        EnsureRuntimeBootstrap();

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Update()
    {
        if (hasActiveSession && currentGameData != null && !LobbyController.IsInLobby && Time.timeScale > 0f)
        {
            currentGameData.playTimeSeconds += Time.deltaTime;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus && hasActiveSession)
        {
            SaveGame();
        }
    }

    private void OnApplicationQuit()
    {
        if (hasActiveSession)
        {
            SaveGame();
        }
    }

    public bool HasAnySave()
    {
        for (int i = 0; i < 3; i++)
        {
            if (!IsSlotEmpty(i)) return true;
        }
        return false;
    }

    public int GetFirstEmptySlot()
    {
        for (int i = 0; i < 3; i++)
        {
            if (IsSlotEmpty(i)) return i;
        }
        return -1;
    }

    public int GetOldestSaveSlot()
    {
        int oldestSlot = 0;
        DateTime oldestTime = DateTime.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            string path = GetSlotPath(i);
            if (!File.Exists(path)) continue;
            DateTime writeTime = File.GetLastWriteTime(path);
            if (writeTime < oldestTime)
            {
                oldestTime = writeTime;
                oldestSlot = i;
            }
        }
        return oldestSlot;
    }

    public string GetSlotPath(int slotIndex)
    {
        return Path.Combine(Application.persistentDataPath, $"save_{slotIndex}.json");
    }

    public GameData ReadSlotData(int slotIndex)
    {
        string path = GetSlotPath(slotIndex);
        if (!File.Exists(path)) return null;

        try
        {
            string json = File.ReadAllText(path);
            GameData data = JsonUtility.FromJson<GameData>(json);
            if (data != null)
            {
                data.EnsureInitialized();
            }
            return data;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"SaveManager: Failed reading slot {slotIndex}: {ex.Message}");
            return null;
        }
    }

    public bool CopySlot(int sourceSlot, int targetSlot)
    {
        if (sourceSlot < 0 || sourceSlot >= 3 || targetSlot < 0 || targetSlot >= 3 || sourceSlot == targetSlot)
        {
            return false;
        }

        string srcPath = GetSlotPath(sourceSlot);
        if (!File.Exists(srcPath)) return false;

        try
        {
            string json = File.ReadAllText(srcPath);
            GameData copy = JsonUtility.FromJson<GameData>(json);
            if (copy == null) return false;
            copy.saveId = Guid.NewGuid().ToString("N");
            copy.lastSaveDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            if (string.IsNullOrEmpty(copy.saveName))
            {
                copy.saveName = $"Сохранение {targetSlot + 1} — {copy.locationName}";
            }
            File.WriteAllText(GetSlotPath(targetSlot), JsonUtility.ToJson(copy, true));
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"SaveManager: CopySlot failed: {ex.Message}");
            return false;
        }
    }

    public void StartNewGameInSlot(int slotIndex, string customSaveName = null)
    {
        SetSlot(slotIndex);
        currentGameData = new GameData();
        currentGameData.ResetForNewGame();
        currentGameData.locationName = "Зимнее стойбище";
        currentGameData.saveName = string.IsNullOrEmpty(customSaveName)
            ? $"Сохранение {slotIndex + 1} — {currentGameData.locationName}"
            : customSaveName;
        hasActiveSession = true;
        SaveGame();
        RefreshSceneInventoryAndBags();
        OnNewGameStarted?.Invoke(slotIndex);
    }

    public void LoadSlotAndStartSession(int slotIndex)
    {
        SetSlot(slotIndex);
        LoadGame();
        hasActiveSession = true;
        RefreshSceneInventoryAndBags();
        OnSaveSlotLoaded?.Invoke(slotIndex);
    }

    private void RefreshSceneInventoryAndBags()
    {
        PlayerInventory inventory = PlayerInventory.Instance;
        if (inventory != null)
        {
            inventory.RefreshUI();
        }

        BagSystem bagSystem = FindObjectOfType<BagSystem>();
        if (bagSystem != null)
        {
            bagSystem.UpdateVisuals();
        }
    }

    public void DeleteSave(int slotIndex)
    {
        string path = GetSlotPath(slotIndex);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        if (currentSlot == slotIndex && !HasAnySave())
        {
            hasActiveSession = false;
        }
    }

    public int GetLatestSaveSlot()
    {
        int latestSlot = -1;
        DateTime latestTime = DateTime.MinValue;

        for (int i = 0; i < 3; i++)
        {
            string path = GetSlotPath(i);
            if (!File.Exists(path))
            {
                continue;
            }

            DateTime writeTime = File.GetLastWriteTime(path);
            if (writeTime > latestTime)
            {
                latestTime = writeTime;
                latestSlot = i;
            }
        }

        return latestSlot >= 0 ? latestSlot : 0;
    }

    public void SaveGame()
    {
        if (currentGameData == null)
        {
            Debug.LogWarning("SaveManager: currentGameData == null. Creating a fresh save state.");
            currentGameData = new GameData();
        }

        if (string.IsNullOrEmpty(savePath))
        {
            RefreshSavePath();
        }

        currentGameData.EnsureInitialized();
        currentGameData.player.lastSceneName = SceneManager.GetActiveScene().name;
        currentGameData.lastSaveDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        currentGameData.SyncLegacyFieldsFromInventory();

        string json = JsonUtility.ToJson(currentGameData, true);
        File.WriteAllText(savePath, json);
        Debug.Log("Game saved to: " + savePath);
    }

    public void LoadGame()
    {
        if (!File.Exists(savePath))
        {
            Debug.Log("Save file was not found. Creating new game data.");
            NewGame();
            return;
        }

        string json = File.ReadAllText(savePath);
        currentGameData = JsonUtility.FromJson<GameData>(json);

        if (currentGameData == null)
        {
            Debug.LogWarning("SaveManager: save file is empty or broken. Recreating save.");
            currentGameData = new GameData();
            SaveGame();
            return;
        }

        currentGameData.MigrateLegacyIfNeeded();
        Debug.Log("Game loaded successfully.");
    }

    public void NewGame()
    {
        currentGameData = new GameData();
        currentGameData.ResetForNewGame();
        SaveGame();
        Debug.Log("Created a clean save for slot: " + currentSlot);
    }

    public void ChangeSlot(int slotIndex)
    {
        currentSlot = slotIndex;
        fileName = $"save_{slotIndex}.json";
        RefreshSavePath();
        LoadGame();
        OnSaveSlotLoaded?.Invoke(slotIndex);
    }

    public void ResetCurrentData()
    {
        currentGameData = new GameData();
        currentGameData.ResetForNewGame();
        SaveGame();

        PlayerInventory inventory = PlayerInventory.Instance;
        if (inventory != null)
        {
            inventory.RefreshUI();
        }
        else
        {
            Debug.LogWarning("SaveManager: PlayerInventory not found, inventory UI was not refreshed.");
        }

        BagSystem bagSystem = FindObjectOfType<BagSystem>();
        if (bagSystem != null)
        {
            bagSystem.UpdateVisuals();
        }
        else
        {
            Debug.LogWarning("SaveManager: BagSystem not found, bag visuals were not refreshed.");
        }

        OnNewGameStarted?.Invoke(currentSlot);
        Debug.Log("Current slot progress was reset.");
    }

    public void SetSlot(int slotIndex)
    {
        currentSlot = slotIndex;
        fileName = $"save_{slotIndex}.json";
        RefreshSavePath();
    }

    public bool IsSlotEmpty(int slotIndex)
    {
        string path = Path.Combine(Application.persistentDataPath, $"save_{slotIndex}.json");
        return !File.Exists(path);
    }

    private void RefreshSavePath()
    {
        savePath = Path.Combine(Application.persistentDataPath, fileName);
    }

    private void EnsureRuntimeBootstrap()
    {
        if (GetComponent<P0SliceBootstrap>() == null)
        {
            gameObject.AddComponent<P0SliceBootstrap>();
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (currentGameData != null)
        {
            currentGameData.player.lastSceneName = scene.name;
        }
    }
}
