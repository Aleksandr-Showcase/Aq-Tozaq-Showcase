using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class CampfireHub : MonoBehaviour
{
    [Serializable]
    public class UpgradeCost
    {
        public int wood;
        public int stone;
        public int chiy;

        public string ToDisplayText()
        {
            List<string> parts = new List<string>();

            if (wood > 0)
            {
                parts.Add($"{wood} дров");
            }

            if (stone > 0)
            {
                parts.Add($"{stone} камня");
            }

            if (chiy > 0)
            {
                parts.Add($"{chiy} чия");
            }

            return parts.Count > 0 ? string.Join(" | ", parts) : "бесплатно";
        }
    }

    public const int MaxLevel = 5;

    public static event Action<CampfireHub> OnCampfireStabilized;
    public static event Action<CampfireHub> OnCampfireUpgraded;
    public static event Action<CampfireHub> OnCampfireFueled;

    private static readonly List<CampfireHub> ActiveHubs = new List<CampfireHub>();

    [Header("Fuel")]
    public float startingFuel = 180f;
    public float woodFuelValue = 60f;
    public int woodPerFuelAction = 2;
    public float[] maxFuelByLevel = { 260f, 420f, 640f, 920f, 999999f };
    public float[] burnPerSecondByLevel = { 0.035f, 0.022f, 0.014f, 0.008f, 0f };

    [Header("Warmth")]
    public float[] warmthRadiusByLevel = { 12f, 20f, 30f, 45f, 99999f };
    public float[] warmthPerSecondByLevel = { 1.05f, 1.35f, 1.7f, 2.15f, 2.75f };
    public float interactionDistance = 7f;

    [Header("Visual Scale")]
    public float[] visualScaleByLevel = { 1f, 1.15f, 1.35f, 1.6f, 1.9f };

    [Header("Upgrade Costs")]
    public UpgradeCost level2Cost = new UpgradeCost { wood = 6, stone = 10, chiy = 0 };
    public UpgradeCost level3Cost = new UpgradeCost { wood = 10, stone = 18, chiy = 6 };
    public UpgradeCost level4Cost = new UpgradeCost { wood = 16, stone = 26, chiy = 12 };
    public UpgradeCost level5Cost = new UpgradeCost { wood = 22, stone = 36, chiy = 18 };

    private bool stabilizedEventSent;
    private Vector3 baseLocalScale = Vector3.one;
    private bool baseScaleCaptured;
    private Transform fireVisualRoot;
    private Vector3 fireBaseLocalScale = Vector3.one;
    private Vector3 fireBaseLocalPosition;
    private bool fireBaseCaptured;
    private ParticleSystem[] cachedParticleSystems;
    private Vector3[] particleBaseShapeScale;
    private float[] particleBaseStartSize;
    private float[] particleBaseStartSpeed;
    private Light[] cachedLights;
    private float[] lightBaseIntensity;
    private float[] lightBaseRange;

    public bool IsBuilt => Level > 0;
    public int Level { get; private set; }
    public float CurrentFuel { get; private set; }
    public bool IsEternal => Level >= MaxLevel;
    public bool HasActiveFire => IsBuilt && (IsEternal || CurrentFuel > 0.01f);

    private void Awake()
    {
        CaptureBaseScale();
        CaptureFireVisuals();

        if (!ActiveHubs.Contains(this))
        {
            ActiveHubs.Add(this);
        }
    }

    private void Start()
    {
        if (SaveManager.Instance != null && SaveManager.Instance.currentGameData != null)
        {
            LoadFromSave(SaveManager.Instance.currentGameData.aul);
        }
    }

    private void OnDestroy()
    {
        ActiveHubs.Remove(this);
    }

    private void Update()
    {
        BurnFuel();
        TryRaiseStabilizedEvent();
        SyncSaveState();
    }

    public void LoadFromSave(AulState aulState)
    {
        if (aulState == null)
        {
            return;
        }

        int savedLevel = UpgradeLegacyLevel(aulState);
        if (savedLevel == 0 && aulState.campfireRingBuilt)
        {
            savedLevel = 2;
        }
        else if (savedLevel == 0 && (aulState.campfireBuilt || aulState.campfireFuel > 0.01f || aulState.campfireStabilized))
        {
            savedLevel = 1;
        }

        Level = savedLevel;
        CurrentFuel = IsEternal
            ? GetMaxFuelForLevel(Level)
            : Mathf.Clamp(aulState.campfireFuel, 0f, GetMaxFuelForLevel(Mathf.Max(Level, 1)));
        stabilizedEventSent = aulState.campfireStabilized || HasActiveFire;

        ApplyVisualLevel();
        SyncSaveState();
    }

    public void InitializeAsNewlyBuilt()
    {
        Level = Mathf.Max(Level, 1);
        CurrentFuel = Mathf.Clamp(startingFuel, 0f, GetMaxFuelForLevel(Level));
        stabilizedEventSent = false;
        ApplyVisualLevel();
        TryRaiseStabilizedEvent();
        SyncSaveState();
    }

    public bool TryAddFuel(PlayerInventory inventory)
    {
        if (!CanAddFuel(inventory))
        {
            return false;
        }

        inventory.RemoveResource(ResourceType.Wood, woodPerFuelAction);
        CurrentFuel = Mathf.Min(GetMaxFuelForLevel(Level), CurrentFuel + woodPerFuelAction * woodFuelValue);

        TryRaiseStabilizedEvent();
        SyncSaveState();
        OnCampfireFueled?.Invoke(this);
        SaveManager.Instance?.SaveGame();
        return true;
    }

    public bool TryUpgrade(PlayerInventory inventory)
    {
        if (!CanUpgrade(inventory))
        {
            return false;
        }

        UpgradeCost cost = GetUpgradeCost(Level + 1);
        SpendUpgradeResources(inventory, cost);
        Level = Mathf.Clamp(Level + 1, 1, MaxLevel);

        if (IsEternal)
        {
            CurrentFuel = GetMaxFuelForLevel(Level);
        }
        else
        {
            CurrentFuel = Mathf.Clamp(CurrentFuel + 90f, 0f, GetMaxFuelForLevel(Level));
        }

        ApplyVisualLevel();
        TryRaiseStabilizedEvent();
        SyncSaveState();
        OnCampfireUpgraded?.Invoke(this);
        SaveManager.Instance?.SaveGame();
        return true;
    }

    public float GetWarmthRadius()
    {
        if (!IsBuilt)
        {
            return 0f;
        }

        return GetLevelValue(warmthRadiusByLevel, Level, 0f);
    }

    public float GetWarmthPerSecond()
    {
        if (!HasActiveFire)
        {
            return 0f;
        }

        return GetLevelValue(warmthPerSecondByLevel, Level, 0f);
    }

    public bool IsInWarmthRange(Vector3 position)
    {
        if (!HasActiveFire)
        {
            return false;
        }

        if (IsEternal)
        {
            return true;
        }

        return Vector3.Distance(transform.position, position) <= GetWarmthRadius();
    }

    public bool IsInInteractionRange(Vector3 position)
    {
        return IsBuilt && Vector3.Distance(transform.position, position) <= interactionDistance;
    }

    public string GetCampfireTitle()
    {
        return Level switch
        {
            1 => "Костер I",
            2 => "Костер II",
            3 => "Костер III",
            4 => "Костер IV",
            5 => "Вечный огонь",
            _ => "Костер"
        };
    }

    public string GetFuelStatusText()
    {
        if (!IsBuilt)
        {
            return "Костер еще не построен";
        }

        if (IsEternal)
        {
            return "Вечный огонь: тепло на всю локацию";
        }

        return $"Топливо: {Mathf.RoundToInt(CurrentFuel)}/{Mathf.RoundToInt(GetMaxFuelForLevel(Level))} | Радиус: {Mathf.RoundToInt(GetWarmthRadius())}м";
    }

    public string GetFuelButtonText()
    {
        return IsEternal ? "Вечный огонь" : $"Подкинуть дрова ({woodPerFuelAction} дров)";
    }

    public string GetUpgradeButtonText()
    {
        if (!IsBuilt)
        {
            return "Построй костер";
        }

        if (Level >= MaxLevel)
        {
            return "Макс. уровень";
        }

        UpgradeCost cost = GetUpgradeCost(Level + 1);
        string targetLabel = Level + 1 >= MaxLevel ? "вечного огня" : $"{Level + 1} ур.";
        return $"Улучшить до {targetLabel} ({cost.ToDisplayText()})";
    }

    public bool CanAddFuel(PlayerInventory inventory)
    {
        return IsBuilt
            && !IsEternal
            && inventory != null
            && inventory.HasResource(ResourceType.Wood, woodPerFuelAction)
            && CurrentFuel < GetMaxFuelForLevel(Level) - 0.01f;
    }

    public bool CanUpgrade(PlayerInventory inventory)
    {
        if (!IsBuilt || Level >= MaxLevel || inventory == null)
        {
            return false;
        }

        UpgradeCost cost = GetUpgradeCost(Level + 1);
        return cost != null && HasUpgradeResources(inventory, cost);
    }

    public static CampfireHub GetBestHub(Vector3 position)
    {
        CampfireHub bestHub = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < ActiveHubs.Count; i++)
        {
            CampfireHub hub = ActiveHubs[i];
            if (hub == null || !hub.IsInWarmthRange(position))
            {
                continue;
            }

            float distance = hub.IsEternal ? 0f : Vector3.Distance(position, hub.transform.position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestHub = hub;
            }
        }

        return bestHub;
    }

    public static CampfireHub GetNearestHub(Vector3 position, float maxDistance)
    {
        CampfireHub bestHub = null;
        float bestDistance = maxDistance;

        for (int i = 0; i < ActiveHubs.Count; i++)
        {
            CampfireHub hub = ActiveHubs[i];
            if (hub == null || !hub.IsBuilt)
            {
                continue;
            }

            float distance = Vector3.Distance(position, hub.transform.position);
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                bestHub = hub;
            }
        }

        return bestHub;
    }

    private void BurnFuel()
    {
        if (!IsBuilt || IsEternal || CurrentFuel <= 0f)
        {
            if (!IsBuilt || !IsEternal)
            {
                CurrentFuel = Mathf.Max(0f, CurrentFuel);
            }

            return;
        }

        float burnRate = GetLevelValue(burnPerSecondByLevel, Level, 0f);
        CurrentFuel = Mathf.Max(0f, CurrentFuel - burnRate * Time.deltaTime);
    }

    private void TryRaiseStabilizedEvent()
    {
        if (!HasActiveFire || stabilizedEventSent)
        {
            return;
        }

        stabilizedEventSent = true;
        SyncSaveState();
        OnCampfireStabilized?.Invoke(this);
    }

    private bool HasUpgradeResources(PlayerInventory inventory, UpgradeCost cost)
    {
        return inventory.HasResource(ResourceType.Wood, cost.wood)
            && inventory.HasResource(ResourceType.Stone, cost.stone)
            && inventory.HasResource(ResourceType.Chiy, cost.chiy);
    }

    private void SpendUpgradeResources(PlayerInventory inventory, UpgradeCost cost)
    {
        if (cost.wood > 0)
        {
            inventory.RemoveResource(ResourceType.Wood, cost.wood);
        }

        if (cost.stone > 0)
        {
            inventory.RemoveResource(ResourceType.Stone, cost.stone);
        }

        if (cost.chiy > 0)
        {
            inventory.RemoveResource(ResourceType.Chiy, cost.chiy);
        }
    }

    private UpgradeCost GetUpgradeCost(int targetLevel)
    {
        return targetLevel switch
        {
            2 => level2Cost,
            3 => level3Cost,
            4 => level4Cost,
            5 => level5Cost,
            _ => null
        };
    }

    private float GetMaxFuelForLevel(int level)
    {
        return GetLevelValue(maxFuelByLevel, level, 0f);
    }

    private float GetLevelValue(float[] values, int level, float fallback)
    {
        if (values == null || values.Length == 0)
        {
            return fallback;
        }

        int index = Mathf.Clamp(level - 1, 0, values.Length - 1);
        return values[index];
    }

    private void SyncSaveState()
    {
        if (SaveManager.Instance == null || SaveManager.Instance.currentGameData == null)
        {
            return;
        }

        AulState aul = SaveManager.Instance.currentGameData.aul;
        aul.campfireBuilt = IsBuilt;
        aul.campfireLevel = Level;
        aul.campfireFuel = CurrentFuel;
        aul.campfireRingBuilt = Level >= 2;
        aul.campfireStabilized = stabilizedEventSent || HasActiveFire;
    }

    private int UpgradeLegacyLevel(AulState aulState)
    {
        int savedLevel = Mathf.Clamp(aulState.campfireLevel, 0, MaxLevel);
        bool looksLikeLegacyEternalSave = savedLevel >= 4 && aulState.campfireFuel > 10000f;
        if (looksLikeLegacyEternalSave)
        {
            savedLevel = MaxLevel;
        }

        return savedLevel;
    }

    private void CaptureBaseScale()
    {
        if (baseScaleCaptured)
        {
            return;
        }

        if (transform.localScale.sqrMagnitude > 0.0001f)
        {
            baseLocalScale = transform.localScale;
        }
        else
        {
            baseLocalScale = Vector3.one;
        }

        baseScaleCaptured = true;
    }

    private void CaptureFireVisuals()
    {
        if (fireBaseCaptured)
        {
            return;
        }

        fireVisualRoot = transform.Find("Fire");
        if (fireVisualRoot != null)
        {
            fireBaseLocalScale = fireVisualRoot.localScale;
            fireBaseLocalPosition = fireVisualRoot.localPosition;
        }

        cachedParticleSystems = GetComponentsInChildren<ParticleSystem>(true);
        particleBaseShapeScale = new Vector3[cachedParticleSystems.Length];
        particleBaseStartSize = new float[cachedParticleSystems.Length];
        particleBaseStartSpeed = new float[cachedParticleSystems.Length];

        for (int i = 0; i < cachedParticleSystems.Length; i++)
        {
            ParticleSystem system = cachedParticleSystems[i];
            var main = system.main;
            var shape = system.shape;

            particleBaseStartSize[i] = main.startSizeMultiplier;
            particleBaseStartSpeed[i] = main.startSpeedMultiplier;
            particleBaseShapeScale[i] = shape.scale;
        }

        cachedLights = GetComponentsInChildren<Light>(true);
        lightBaseIntensity = new float[cachedLights.Length];
        lightBaseRange = new float[cachedLights.Length];

        for (int i = 0; i < cachedLights.Length; i++)
        {
            lightBaseIntensity[i] = cachedLights[i].intensity;
            lightBaseRange[i] = cachedLights[i].range;
        }

        fireBaseCaptured = true;
    }

    private void ApplyVisualLevel()
    {
        CaptureBaseScale();
        CaptureFireVisuals();

        if (!IsBuilt)
        {
            transform.localScale = baseLocalScale;
            return;
        }

        float multiplier = Mathf.Max(0.01f, GetLevelValue(visualScaleByLevel, Level, 1f));
        transform.localScale = baseLocalScale * multiplier;

        ApplyFireVisualScale(multiplier);
    }

    private void ApplyFireVisualScale(float multiplier)
    {
        if (fireVisualRoot != null)
        {
            fireVisualRoot.localScale = fireBaseLocalScale * multiplier;
            fireVisualRoot.localPosition = fireBaseLocalPosition * multiplier;
        }

        if (cachedParticleSystems != null)
        {
            float flameMultiplier = Mathf.Lerp(1f, multiplier, 0.85f);
            for (int i = 0; i < cachedParticleSystems.Length; i++)
            {
                ParticleSystem system = cachedParticleSystems[i];
                if (system == null)
                {
                    continue;
                }

                var main = system.main;
                main.startSizeMultiplier = particleBaseStartSize[i] * flameMultiplier;
                main.startSpeedMultiplier = particleBaseStartSpeed[i] * Mathf.Lerp(1f, multiplier, 0.35f);

                var shape = system.shape;
                shape.scale = particleBaseShapeScale[i] * flameMultiplier;
            }
        }

        if (cachedLights != null)
        {
            float lightScale = Mathf.Lerp(1f, multiplier, 0.75f);
            for (int i = 0; i < cachedLights.Length; i++)
            {
                Light lightComponent = cachedLights[i];
                if (lightComponent == null)
                {
                    continue;
                }

                lightComponent.intensity = lightBaseIntensity[i] * Mathf.Lerp(1f, multiplier, 0.55f);
                lightComponent.range = lightBaseRange[i] * lightScale;
            }
        }
    }
}
