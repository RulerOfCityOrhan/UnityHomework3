using UnityEngine;
using UnityEngine.AI;

// Rakip: yolu NavMeshAgent bulur, arabayı WheelCarController fiziği sürer.
// Bu script sadece direksiyon / gaz / fren kararlarını verir.
public class chaserAI : MonoBehaviour
{
    [Header("Direksiyon")]
    [SerializeField] private float steerRate = 4f;          // direksiyon saniyede en fazla bu kadar değişir (-1..1 aralığında)
    [SerializeField] private float yawDamping = 0.3f;       // zaten dönüyorsa direksiyonu biraz bırak (salınımı önler)
    [SerializeField] private float steerDeadZone = 1.5f;    // derece; bunun altındaki sapmaları yok say

    [Header("Hız (km/h)")]
    [SerializeField] private float maxSpeed = 160f;         // düzlükte gidebildiği en yüksek hız
    [SerializeField] private float cornerMaxSpeed = 100f;   // hafif viraj
    [SerializeField] private float cornerMinSpeed = 60f;    // 90 derecelik viraj
    [SerializeField] private float brakeDeceleration = 8f;  // m/s², virajdan önce yavaşlama hesabı için
    [SerializeField] private float ignoreTurnAngle = 15f;   // derece; bundan az kırılan köşeler (neredeyse düz yol) hızı sınırlamaz
    [SerializeField] private int cornersToCheck = 3;
    [SerializeField] private float throttleRange = 5f;      // m/s, bu kadar yavaşsa tam gaz
    [SerializeField] private float brakeMargin = 3f;        // m/s, hedef hızı bu kadar aşarsa fren

    [Header("Yeniden doğma")]
    [SerializeField] private float respawnDistance = 150f;
    [SerializeField] private float closeRange = 30f;        // m; oyuncuya bu kadar yakınken takılma/yol dışı sayılmaz (çarpıp itebilsin)
    [SerializeField] private float stuckTime = 4f;
    [SerializeField] private float stuckSpeed = 1f;         // m/s
    [SerializeField] private float offMeshTolerance = 6f;   // m; NavMesh kenarından bu kadar uzaklaşırsa "yol dışı"
    [SerializeField] private float offMeshTime = 3f;
    [SerializeField] private float respawnCooldown = 4f;
    [SerializeField] private float spawnMinDistance = 60f;
    [SerializeField] private float spawnMaxDistance = 110f;
    [SerializeField] private float launchSpeedBonus = 40f;  // km/h; ışınlanınca oyuncunun hızına eklenir (sadece başlangıç hızı)
    [SerializeField] private float launchBoostTime = 5f;    // sn; ışınlandıktan sonra bu süre boyunca başlangıç hızını korur (maxSpeed'e fren yapmaz)

    [Header("Başlangıç")]
    [SerializeField] private float startDelay = 0f;

    // Ekranda / Inspector'da izlemek için
    public float TargetSpeedKmh { get; private set; }
    public float SpeedKmh { get; private set; }
    public float DistanceToPlayer { get; private set; }

    private Transform _player;
    private Rigidbody _playerRb;
    private Rigidbody _rb;
    private NavMeshAgent _agent;
    private WheelCarController _car;
    private NavMeshPath _launchPath;

    private float _steer;
    private float _repathTimer;
    private float _stuckTimer, _flipTimer, _offMeshTimer;
    private float _lastRespawnTime = -999f;
    private float _startTime;
    private float _launchSpeed, _launchTime = -999f;
    private readonly Vector3[] _corners = new Vector3[32];

    private void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _car = GetComponent<WheelCarController>();
        _rb = GetComponent<Rigidbody>();
        _agent.updatePosition = false;
        _agent.updateRotation = false;
        _launchPath = new NavMeshPath();
    }

    private void Start()
    {
        _startTime = Time.time;
        if (!FindPlayer())
        {
            Debug.LogWarning("chaserAI: Player tag'li obje bulunamadı, rakip kapatıldı.");
            enabled = false;
        }
    }

    private bool FindPlayer()
    {
        if (_player != null) return true;
        GameObject p = GameObject.FindWithTag("Player");
        if (p == null) return false;
        _player = p.transform;
        _playerRb = p.GetComponent<Rigidbody>();
        return true;
    }

    private void FixedUpdate()
    {
        if (_player == null) return;

        float dt = Time.fixedDeltaTime;
        _agent.nextPosition = transform.position;

        if (Time.time - _startTime < startDelay)
        {
            _car.chaserControll(0f, 0f, true);
            return;
        }

        // Yol: 0.2 sn'de bir yeniden hesapla
        _repathTimer -= dt;
        if (_repathTimer <= 0f && _agent.isOnNavMesh)
        {
            _agent.SetDestination(_player.position);
            _repathTimer = 0.2f;
        }

        float distance = Vector3.Distance(transform.position, _player.position);
        DistanceToPlayer = distance;

        // ---- Direksiyon ----
        Vector3 forward = transform.forward;
        forward.y = 0f;
        Vector3 toTarget = _agent.steeringTarget - transform.position;
        toTarget.y = 0f;

        float angle = toTarget.sqrMagnitude > 0.01f ? Vector3.SignedAngle(forward, toTarget, Vector3.up) : 0f;
        if (Mathf.Abs(angle) < steerDeadZone) angle = 0f;

        float steerRange = Mathf.Max(_car.dynamicSteerAngle, 1f);
        float targetSteer = Mathf.Clamp(angle / steerRange, -1f, 1f);
        targetSteer = Mathf.Clamp(targetSteer - yawDamping * _rb.angularVelocity.y, -1f, 1f);
        _steer = Mathf.MoveTowards(_steer, targetSteer, steerRate * dt);

        // ---- Hız ----
        float v = Vector3.Dot(_rb.linearVelocity, transform.forward);       // ileri hız (m/s)
        // Amaç en kısa sürede yakalamak: oyuncunun hızına bakmadan gidebildiği kadar hızlı git,
        // sadece önündeki virajlara göre (savrulmadan dönebileceği kadar) yavaşla.
        // Işınlandıktan hemen sonra üst sınır, ışınlanma hızı (yoksa maxSpeed'i aşan başlangıç hızını hemen frenleyip kaybederdi).
        float speedCap = maxSpeed / 3.6f;
        if (Time.time - _launchTime < launchBoostTime) speedCap = Mathf.Max(speedCap, _launchSpeed);
        float target = Mathf.Min(CornerSpeedLimit(), speedCap);
        TargetSpeedKmh = target * 3.6f;
        SpeedKmh = v * 3.6f;

        float throttle = 0f;
        bool brake = false;
        float diff = target - v;
        if (diff > 0f) throttle = Mathf.Clamp01(diff / throttleRange);
        else if (diff < -brakeMargin) brake = true;

        _car.chaserControll(_steer, throttle, brake);

        // ---- Yeniden doğma kontrolleri ----
        // Oyuncunun yakınındayken (çarpışıp iterken) takılma ve yol dışı sayılmaz; sadece ters dönme sayılır.
        bool nearPlayer = distance < closeRange;

        _stuckTimer = (!nearPlayer && throttle > 0.3f && Mathf.Abs(v) < stuckSpeed) ? _stuckTimer + dt : 0f;
        _flipTimer = transform.up.y < 0.3f ? _flipTimer + dt : 0f;

        // NavMesh duvarlardan Car radius'u kadar içeride bittiği için kenara yaklaşmak normal; tolerans geniş.
        Vector3 meshOffset = _agent.nextPosition - transform.position;
        meshOffset.y = 0f;
        bool offMesh = !_agent.isOnNavMesh || meshOffset.magnitude > offMeshTolerance;
        _offMeshTimer = (!nearPlayer && offMesh) ? _offMeshTimer + dt : 0f;

        bool needRespawn = distance > respawnDistance || _stuckTimer > stuckTime || _flipTimer > 1.5f || _offMeshTimer > offMeshTime;
        if (needRespawn && Time.time - _lastRespawnTime > respawnCooldown)
        {
            Respawn();
        }
    }

    private float PlayerSpeed()
    {
        return _playerRb != null ? _playerRb.linearVelocity.magnitude : 0f;
    }

    // Önündeki virajlara göre şu anda izin verilen en yüksek hız (m/s).
    // Virajdan ÖNCE yavaşlaması için: v² = vViraj² + 2·a·s
    private float CornerSpeedLimit()
    {
        float limit = float.MaxValue;
        if (!_agent.hasPath) return limit;

        int count = _agent.path.GetCornersNonAlloc(_corners);
        if (count < 3) return limit;

        // steeringTarget'ın listedeki yeri
        int start = 1;
        for (int i = 1; i < count; i++)
        {
            if ((_corners[i] - _agent.steeringTarget).sqrMagnitude < 0.25f) { start = i; break; }
        }

        float s = 0f;
        Vector3 prev = transform.position;
        for (int k = start; k < count - 1 && k < start + cornersToCheck; k++)
        {
            s += Vector3.Distance(prev, _corners[k]);

            Vector3 inDir = _corners[k] - prev;
            Vector3 outDir = _corners[k + 1] - _corners[k];
            inDir.y = 0f;
            outDir.y = 0f;
            prev = _corners[k];
            if (inDir.sqrMagnitude < 0.01f || outDir.sqrMagnitude < 0.01f) continue;

            float turn = Vector3.Angle(inDir, outDir);
            if (turn < ignoreTurnAngle) continue; // neredeyse düz: yavaşlamaya gerek yok
            float cornerSpeed = Mathf.Lerp(cornerMaxSpeed, cornerMinSpeed, Mathf.InverseLerp(ignoreTurnAngle, 90f, turn)) / 3.6f;
            float allowed = Mathf.Sqrt(cornerSpeed * cornerSpeed + 2f * brakeDeceleration * s);
            limit = Mathf.Min(limit, allowed);
        }
        return limit;
    }

    private void Respawn()
    {
        _lastRespawnTime = Time.time;
        Vector3 eye = _player.position + Vector3.up * 1.5f;

        if (ChaserSpawnUtil.TryFindSpawn(_player.position, _player.forward, eye, _agent.agentTypeID,
                                         spawnMinDistance, spawnMaxDistance,
                                         out Vector3 pos, out Quaternion rot))
        {
            PlaceAndLaunch(pos, rot);
        }
        // bulunamazsa cooldown sonra tekrar dener
    }

    /// <summary>
    /// Rakibi verilen NavMesh noktasına koyar, oyuncuya giden yolu hemen hesaplar,
    /// yolun ilk köşesine döndürür ve oyuncunun hızıyla ileri doğru başlatır.
    /// İlk doğmada (GameSceneInitializer) ve yeniden doğmada kullanılır.
    /// </summary>
    public void PlaceAndLaunch(Vector3 navMeshPos, Quaternion fallbackRotation)
    {
        FindPlayer();

        _rb.linearVelocity = Vector3.zero;
        _rb.angularVelocity = Vector3.zero;
        _agent.Warp(navMeshPos);

        // Yolu beklemeden (senkron) hesapla ve agent'a ver
        Quaternion rot = fallbackRotation;
        if (_player != null && _agent.isOnNavMesh)
        {
            Vector3 target = _player.position;
            NavMeshQueryFilter filter = new NavMeshQueryFilter { agentTypeID = _agent.agentTypeID, areaMask = NavMesh.AllAreas };
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 5f, filter)) target = hit.position;

            if (_agent.CalculatePath(target, _launchPath) && _launchPath.corners.Length >= 2)
            {
                _agent.SetPath(_launchPath);
                Vector3 dir = _launchPath.corners[1] - _launchPath.corners[0];
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f) rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }

        Vector3 pos = navMeshPos + Vector3.up * 0.5f;
        _rb.position = pos;
        _rb.rotation = rot;
        transform.SetPositionAndRotation(pos, rot);

        // Oyuncudan belirgin şekilde hızlı, yola doğru başla (arayı kapatabilsin)
        _launchSpeed = PlayerSpeed() + launchSpeedBonus / 3.6f;
        _launchTime = Time.time;
        _rb.linearVelocity = rot * Vector3.forward * _launchSpeed;

        _steer = 0f;
        _stuckTimer = _flipTimer = _offMeshTimer = 0f;
        _repathTimer = 0.2f;
        _lastRespawnTime = Time.time;
    }

    private void OnDrawGizmosSelected()
    {
        if (_agent == null || !_agent.hasPath) return;
        Vector3[] c = _agent.path.corners;
        Gizmos.color = Color.yellow;
        for (int i = 0; i < c.Length - 1; i++) Gizmos.DrawLine(c[i], c[i + 1]);
        Gizmos.color = Color.red;
        Gizmos.DrawSphere(_agent.steeringTarget, 0.5f);
    }
}
