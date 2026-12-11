using UnityEngine;

[CreateAssetMenu(fileName = "NewCarData", menuName = "Vehicles/CarData")]
public class CarData : ScriptableObject
{
    public string carName;
    public GameObject menuPreviewPrefab;
    public GameObject playableCarPrefab;

    [Range(0f,100f)] public float speedStat;
    [Range(0f,100f)] public float handlingStat;
}
