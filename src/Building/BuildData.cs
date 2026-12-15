using UnityEngine;

[System.Serializable]
public class BuildCost
{
    public string resource;
    public int required;
    public int current;

    // Legacy поля оставлены для совместимости существующих данных/скриптов.
    public ResourceType type;
    public int amount;
}

[CreateAssetMenu(menuName = "Building/Build Data")]
public class BuildData : ScriptableObject
{
    public string buildName;
    public GameObject prefab;

    public BuildCost[] costs;
}
