using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuildTile : MonoBehaviour
{
    [Serializable]
    public class BuildCost
    {
        public string resource;
        public int required;
        public int current;
    }

    public static event Action<BuildTile, GameObject> OnBuildCompleted;

    [Header("P0 Slice")]
    public string buildId = string.Empty;
    public bool suppressFinalPrefabSpawn;

    public List<BuildCost> costs = new List<BuildCost>();
    public GameObject finalPrefab;

    [Header("Drop Prefabs (ВАЖНО)")]
    public GameObject woodDropPrefab;
    public GameObject stoneDropPrefab;
    public GameObject chiyDropPrefab;

    [Header("Build Settings")]
    public float spawnBackOffset = 2f;
    public float spawnScale = 0.3f;
    public float contributionInterval = 0.15f;
    public int contributionUnitsPerTick = 1;

    [Header("Audio (не обязательно)")]
    public AudioClip buildCompleteSound;

    [Header("UI")]
    public Canvas worldCanvas;
    public Vector3 canvasOffset = new Vector3(0f, 1f, 0f);
    public Image progressFill;
    public TMP_Text progressText;

    private PlayerInventory currentInventory;
    private AudioSource cachedAudioSource;
    private Coroutine fillRoutine;
    private Coroutine fillPulseRoutine;
    private Coroutine autoBuildRoutine;
    private bool playerInside;
    private Vector3 progressFillBaseScale = Vector3.one;
    private bool progressFillScaleCaptured;

    public GameObject SpawnedFinalObject { get; private set; }

    private void Awake()
    {
        InitializeUI();
        UpdateUI();
    }

    private void OnEnable()
    {
        PlayerInventory.OnInventoryChanged += HandleInventoryChanged;
    }

    private void OnDisable()
    {
        PlayerInventory.OnInventoryChanged -= HandleInventoryChanged;
        StopAutoBuild();
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerInventory inv = other.GetComponentInParent<PlayerInventory>();
        if (inv == null)
        {
            return;
        }

        currentInventory = inv;
        playerInside = true;

        StartAutoBuild();

        if (worldCanvas != null)
        {
            worldCanvas.gameObject.SetActive(true);
        }

        UpdateUI();
    }

    private void OnTriggerExit(Collider other)
    {
        PlayerInventory inv = other.GetComponentInParent<PlayerInventory>();
        if (inv == null)
        {
            return;
        }

        if (currentInventory == inv)
        {
            currentInventory = null;
        }

        playerInside = false;
        StopAutoBuild();

        if (worldCanvas != null)
        {
            worldCanvas.gameObject.SetActive(false);
        }

        UpdateUI();
    }

    public Vector3 GetFinalSpawnPosition()
    {
        return transform.position - transform.forward * spawnBackOffset;
    }

    public Quaternion GetFinalSpawnRotation()
    {
        return Quaternion.Euler(0f, transform.eulerAngles.y + 90f, 0f);
    }

    public void RefreshPresentation()
    {
        UpdateUI();
    }

    private void StartAutoBuild()
    {
        if (autoBuildRoutine != null)
        {
            StopCoroutine(autoBuildRoutine);
        }

        autoBuildRoutine = StartCoroutine(AutoBuildRoutine());
    }

    private void StopAutoBuild()
    {
        if (autoBuildRoutine == null)
        {
            return;
        }

        StopCoroutine(autoBuildRoutine);
        autoBuildRoutine = null;
    }

    private IEnumerator AutoBuildRoutine()
    {
        WaitForSeconds wait = new WaitForSeconds(Mathf.Max(0.05f, contributionInterval));

        while (playerInside)
        {
            if (currentInventory != null && !IsComplete())
            {
                TryContributeStep(currentInventory);
            }

            yield return wait;
        }

        autoBuildRoutine = null;
    }

    private void TryContributeStep(PlayerInventory inventory)
    {
        if (inventory == null || IsComplete())
        {
            UpdateUI();
            return;
        }

        bool changed = false;
        int remainingUnits = Mathf.Max(1, contributionUnitsPerTick);

        for (int i = 0; i < costs.Count && remainingUnits > 0; i++)
        {
            BuildCost cost = costs[i];
            if (cost.current >= cost.required)
            {
                continue;
            }

            int available = Get(cost.resource);
            if (available <= 0)
            {
                continue;
            }

            int need = cost.required - cost.current;
            int take = Mathf.Min(need, available, remainingUnits);
            if (take <= 0)
            {
                continue;
            }

            Remove(cost.resource, take);
            cost.current += take;
            remainingUnits -= take;
            changed = true;

            GameObject prefab = GetDropPrefab(cost.resource);
            if (prefab != null)
            {
                for (int j = 0; j < take; j++)
                {
                    StartCoroutine(SendResourceVisual(prefab));
                }
            }
        }

        if (!changed)
        {
            UpdateUI();
            return;
        }

        UpdateUI();

        if (IsComplete())
        {
            StopAutoBuild();
            BuildFinal();
        }
    }

    private void BuildFinal()
    {
        StopAutoBuild();

        if (!suppressFinalPrefabSpawn && finalPrefab != null)
        {
            GameObject builtObject = Instantiate(finalPrefab, GetFinalSpawnPosition(), GetFinalSpawnRotation());
            SpawnedFinalObject = builtObject;
            Vector3 targetScale = builtObject.transform.localScale * Mathf.Max(0.01f, spawnScale);
            builtObject.transform.localScale = Vector3.zero;
            StartCoroutine(FinalizeBuild(builtObject, targetScale));
            return;
        }

        OnBuildCompleted?.Invoke(this, null);
        Destroy(gameObject);
    }

    private IEnumerator FinalizeBuild(GameObject builtObject, Vector3 targetScale)
    {
        yield return SpawnAnim(builtObject, targetScale);
        PlayBuildCompleteSound();

        OnBuildCompleted?.Invoke(this, builtObject);
        Destroy(gameObject);
    }

    private IEnumerator SpawnAnim(GameObject obj, Vector3 target)
    {
        float time = 0f;
        float duration = 0.25f;

        while (time < duration)
        {
            float t = time / duration;
            t = Mathf.Sin(t * Mathf.PI * 0.5f);
            obj.transform.localScale = Vector3.Lerp(Vector3.zero, target, t);

            time += Time.deltaTime;
            yield return null;
        }

        obj.transform.localScale = target;
    }

    private IEnumerator SendResourceVisual(GameObject prefab)
    {
        if (prefab == null || currentInventory == null)
        {
            yield break;
        }

        GameObject obj = Instantiate(prefab, currentInventory.transform.position, Quaternion.identity);

        Rigidbody rb = obj.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
        }

        Collider col = obj.GetComponent<Collider>();
        if (col != null)
        {
            col.enabled = false;
        }

        float time = 0f;
        float duration = 0.3f;
        Vector3 start = obj.transform.position;
        Vector3 end = transform.position;

        while (time < duration)
        {
            if (obj == null)
            {
                yield break;
            }

            obj.transform.position = Vector3.Lerp(start, end, time / duration);
            time += Time.deltaTime;
            yield return null;
        }

        if (obj != null)
        {
            obj.transform.position = end;
            Destroy(obj);
        }
    }

    private GameObject GetDropPrefab(string resource)
    {
        switch (resource)
        {
            case "wood":
                return woodDropPrefab;
            case "stone":
                return stoneDropPrefab;
            case "chiy":
                return chiyDropPrefab;
            default:
                return null;
        }
    }

    private int Get(string resource)
    {
        switch (resource)
        {
            case "wood":
                return currentInventory.wood;
            case "stone":
                return currentInventory.stone;
            case "chiy":
                return currentInventory.chiy;
            default:
                return 0;
        }
    }

    private void Remove(string resource, int amount)
    {
        switch (resource)
        {
            case "wood":
                currentInventory.RemoveResource(ResourceType.Wood, amount);
                break;
            case "stone":
                currentInventory.RemoveResource(ResourceType.Stone, amount);
                break;
            case "chiy":
                currentInventory.RemoveResource(ResourceType.Chiy, amount);
                break;
        }
    }

    private bool IsComplete()
    {
        foreach (BuildCost cost in costs)
        {
            if (cost.current < cost.required)
            {
                return false;
            }
        }

        return true;
    }

    private void InitializeUI()
    {
        ConfigureAudioSource();

        if (worldCanvas != null)
        {
            worldCanvas.renderMode = RenderMode.WorldSpace;

            if (worldCanvas.transform.parent != transform)
            {
                worldCanvas.transform.SetParent(transform, false);
            }

            worldCanvas.transform.localPosition = canvasOffset;
            worldCanvas.gameObject.SetActive(false);
        }

        EnsureProgressFillReference();

        if (progressFill != null)
        {
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Horizontal;
            progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            progressFill.fillAmount = 0f;

            RectTransform fillRect = progressFill.rectTransform;
            CaptureProgressFillBaseScale(fillRect);
            fillRect.localScale = progressFillBaseScale;
            fillRect.SetAsLastSibling();

            HorizontalLayoutGroup layout = progressFill.GetComponentInParent<HorizontalLayoutGroup>();
            if (layout != null)
            {
                Debug.LogWarning($"[BuildTile] Layout Group may break fill bar size on {name}. Check ProgressRoot hierarchy.", this);
            }
        }
    }

    private void UpdateUI()
    {
        int totalRequired = 0;
        int totalCurrent = 0;

        foreach (BuildCost cost in costs)
        {
            totalRequired += cost.required;
            totalCurrent += cost.current;
        }

        if (progressFill != null)
        {
            float target = totalRequired > 0 ? (float)totalCurrent / totalRequired : 0f;
            Debug.Log($"[BuildTile] {name} progress fill = {target:0.00} ({totalCurrent}/{totalRequired})", this);

            if (fillRoutine != null)
            {
                StopCoroutine(fillRoutine);
            }

            fillRoutine = StartCoroutine(AnimateFill(target));
        }

        if (progressText != null)
        {
            StringBuilder sb = new StringBuilder();
            foreach (BuildCost cost in costs)
            {
                sb.AppendLine($"{GetLocalizedResourceName(cost.resource)}: {cost.current}/{cost.required}");
            }

            progressText.text = sb.ToString();
        }
    }

    private IEnumerator AnimateFill(float target)
    {
        if (progressFill == null)
        {
            yield break;
        }

        float start = progressFill.fillAmount;
        float time = 0f;
        const float duration = 0.18f;

        while (time < duration)
        {
            progressFill.fillAmount = Mathf.Lerp(start, target, time / duration);
            time += Time.deltaTime;
            yield return null;
        }

        progressFill.fillAmount = target;
        fillRoutine = null;

        if (fillPulseRoutine != null)
        {
            StopCoroutine(fillPulseRoutine);
        }

        fillPulseRoutine = StartCoroutine(PulseFill());
    }

    private IEnumerator PulseFill()
    {
        if (progressFill == null)
        {
            yield break;
        }

        RectTransform fillRect = progressFill.rectTransform;
        CaptureProgressFillBaseScale(fillRect);
        Vector3 baseScale = progressFillBaseScale;
        Vector3 maxScale = progressFillBaseScale * 1.05f;
        float time = 0f;
        const float duration = 0.12f;

        while (time < duration)
        {
            float t = time / duration;
            float curve = Mathf.Sin(t * Mathf.PI);
            fillRect.localScale = Vector3.LerpUnclamped(baseScale, maxScale, curve);
            time += Time.deltaTime;
            yield return null;
        }

        fillRect.localScale = baseScale;
        fillPulseRoutine = null;
    }

    private void HandleInventoryChanged()
    {
        if (playerInside || currentInventory != null)
        {
            UpdateUI();
        }
    }

    private void EnsureProgressFillReference()
    {
        if (progressFill != null && string.Equals(progressFill.gameObject.name, "Fill", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Transform fillTransform = null;
        if (worldCanvas != null)
        {
            fillTransform = worldCanvas.transform.Find("ProgressRoot/Fill") ?? worldCanvas.transform.Find("Fill");
        }

        if (fillTransform == null)
        {
            fillTransform = transform.Find("Canvas/ProgressRoot/Fill") ?? transform.Find("Canvas/Fill");
        }

        if (fillTransform != null)
        {
            Image fillImage = fillTransform.GetComponent<Image>();
            if (fillImage != null)
            {
                progressFill = fillImage;
                Debug.Log($"[BuildTile] Auto-assigned progressFill to '{fillTransform.name}' on {name}.", this);
                return;
            }
        }

        if (progressFill != null)
        {
            Debug.LogWarning($"[BuildTile] progressFill on {name} is assigned to '{progressFill.gameObject.name}', not 'Fill'.", this);
        }
    }

    private void ConfigureAudioSource()
    {
        cachedAudioSource = GetComponent<AudioSource>();
        if (cachedAudioSource == null)
        {
            return;
        }

        cachedAudioSource.playOnAwake = false;
        cachedAudioSource.loop = false;

        if (cachedAudioSource.isPlaying)
        {
            cachedAudioSource.Stop();
        }
    }

    private void PlayBuildCompleteSound()
    {
        if (buildCompleteSound == null)
        {
            return;
        }

        if (cachedAudioSource != null)
        {
            GameObject soundObject = new GameObject($"{name}_BuildCompleteAudio");
            soundObject.transform.position = transform.position;

            AudioSource oneShotSource = soundObject.AddComponent<AudioSource>();
            oneShotSource.outputAudioMixerGroup = cachedAudioSource.outputAudioMixerGroup;
            oneShotSource.volume = cachedAudioSource.volume;
            oneShotSource.pitch = cachedAudioSource.pitch;
            oneShotSource.spatialBlend = cachedAudioSource.spatialBlend;
            oneShotSource.minDistance = cachedAudioSource.minDistance;
            oneShotSource.maxDistance = cachedAudioSource.maxDistance;
            oneShotSource.rolloffMode = cachedAudioSource.rolloffMode;
            oneShotSource.dopplerLevel = cachedAudioSource.dopplerLevel;
            oneShotSource.PlayOneShot(buildCompleteSound, 0.9f);
            Destroy(soundObject, buildCompleteSound.length + 0.25f);
            return;
        }

        AudioSource.PlayClipAtPoint(buildCompleteSound, transform.position, 0.9f);
    }

    private void CaptureProgressFillBaseScale(RectTransform fillRect)
    {
        if (progressFillScaleCaptured || fillRect == null)
        {
            return;
        }

        progressFillBaseScale = fillRect.localScale;
        progressFillScaleCaptured = true;
    }

    private string GetLocalizedResourceName(string resource)
    {
        switch (resource)
        {
            case "wood":
                return "ағаш";
            case "stone":
                return "тас";
            case "chiy":
                return "ши";
            default:
                return resource;
        }
    }
}
