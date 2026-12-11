using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Unity.Cinemachine;

public class GameSceneInitializer : MonoBehaviour
{
    [SerializeField] private Transform playerSpawnPoint;

    [SerializeField] private CarData fallBackCar;
    [SerializeField] private GameObject CMachineCamera;
    [HideInInspector] public CarData carToSpawn {get; private set;}
    [HideInInspector] public GameObject playerCar {get; private set;}

    [Header("Aydınlatma (oyun başlarken uygulanır)")]
    [SerializeField] private bool adjustLighting = true;
    [SerializeField] private Color ambientColor = new Color(0.38f, 0.38f, 0.4f);   // sahnedeki eski değer ~0.17 (çok karanlık)
    [SerializeField] private float sunIntensity = 0.9f;                            // sahnedeki eski değer 0.5

    [Header("Arayüz (boşsa sahnedeki Canvas kullanılır)")]
    [SerializeField] private GameUI gameUI;

    [Header("Dikiz aynası")]
    [SerializeField] private bool rearMirror = true;
    [SerializeField] private Rect mirrorViewport = new Rect(0.35f, 0.84f, 0.3f, 0.14f);
    [SerializeField] private Vector3 mirrorLocalPosition = new Vector3(0f, 1.5f, -2.6f);
    [SerializeField] private float mirrorFieldOfView = 50f;
    [SerializeField] private float mirrorFarClip = 150f;

    [Header("Rakipler")]
    [SerializeField] private GameObject[] chaserPrefabs;
    [SerializeField] private int chaserCount = 1;
    [SerializeField] private float chaserSpawnDelay = 3f;
    [SerializeField] private float chaserSpawnMinDistance = 60f;
    [SerializeField] private float chaserSpawnMaxDistance = 110f;

    void Awake()
    {
        if (adjustLighting) ApplyLighting();

        carToSpawn = CarSelectionManager.selectedCar != null ? CarSelectionManager.selectedCar : fallBackCar;

        if(carToSpawn != null && carToSpawn.playableCarPrefab != null)
        {
            playerCar = Instantiate(carToSpawn.playableCarPrefab, playerSpawnPoint.position, playerSpawnPoint.rotation);
            playerCar.tag = "Player";
        }
        else Debug.LogError("Fall Back Car is not given!");
    }
    private void Start()
    {
        if (playerCar == null) return;

        SetupUI();
        if (rearMirror) CreateRearMirror();
        StartCoroutine(SpawnChasers());

        if (CMachineCamera == null) return;

        CinemachineCamera cmCam = CMachineCamera.GetComponent<CinemachineCamera>();

        if (cmCam == null) return;

        cmCam.Follow = playerCar.transform;
        cmCam.LookAt = playerCar.transform;
    }

    // Ortam ışığını ve güneşi biraz açar (yol ve binalar daha iyi görünsün)
    private void ApplyLighting()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = ambientColor;
        var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
        sh.AddAmbientLight(ambientColor);
        RenderSettings.ambientProbe = sh; // URP ortam ışığını bu probe'dan okur

        Light sun = RenderSettings.sun;
        if (sun == null)
        {
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
        }
        if (sun != null) sun.intensity = sunIntensity;
    }

    // Oyuncuya can ekler ve Canvas'taki GameUI'ye bağlar.
    // GameUI Canvas'a elle eklenmemişse sahnedeki Canvas'a otomatik eklenir.
    private void SetupUI()
    {
        PlayerHealth health = playerCar.GetComponent<PlayerHealth>();
        if (health == null) health = playerCar.AddComponent<PlayerHealth>();

        GameUI ui = gameUI != null ? gameUI : FindAnyObjectByType<GameUI>();
        if (ui == null)
        {
            Canvas canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null) { Debug.LogWarning("GameSceneInitializer: sahnede Canvas yok, arayüz kurulmadı."); return; }
            ui = canvas.gameObject.AddComponent<GameUI>();
        }
        ui.SetPlayer(health);
    }

    // Oyuncu arabasının arkasına bakan küçük bir kamera (ekranın üst ortasında)
    private void CreateRearMirror()
    {
        GameObject mirror = new GameObject("RearMirrorCam");
        mirror.transform.SetParent(playerCar.transform, false);
        mirror.transform.localPosition = mirrorLocalPosition;
        mirror.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        Camera cam = mirror.AddComponent<Camera>();
        cam.rect = mirrorViewport;
        cam.fieldOfView = mirrorFieldOfView;
        cam.farClipPlane = mirrorFarClip;

        Camera main = Camera.main;
        cam.depth = (main != null ? main.depth : 0f) + 1f;
    }

    // Belirli bir süre sonra rastgele renkte rakip(ler)i oyuncunun göremeyeceği bir yerde oluşturur
    private IEnumerator SpawnChasers()
    {
        if (chaserPrefabs == null || chaserPrefabs.Length == 0 || chaserCount <= 0) yield break;

        yield return new WaitForSeconds(chaserSpawnDelay);

        for (int i = 0; i < chaserCount; i++)
        {
            GameObject prefab = chaserPrefabs[Random.Range(0, chaserPrefabs.Length)];
            if (prefab == null) continue;

            NavMeshAgent prefabAgent = prefab.GetComponent<NavMeshAgent>();
            int agentTypeID = prefabAgent != null ? prefabAgent.agentTypeID : 0;

            // Uygun nokta bulunana kadar saniyede bir tekrar dene
            while (true)
            {
                Vector3 eye = playerCar.transform.position + Vector3.up * 1.5f;
                if (ChaserSpawnUtil.TryFindSpawn(playerCar.transform.position, playerCar.transform.forward, eye, agentTypeID,
                                                 chaserSpawnMinDistance, chaserSpawnMaxDistance,
                                                 out Vector3 pos, out Quaternion rot))
                {
                    GameObject chaser = Instantiate(prefab, pos + Vector3.up * 0.5f, rot);
                    chaserAI ai = chaser.GetComponent<chaserAI>();
                    if (ai != null) ai.PlaceAndLaunch(pos, rot); // yola dönük, oyuncunun hızıyla başlasın
                    break;
                }
                yield return new WaitForSeconds(1f);
            }
        }
    }
}
