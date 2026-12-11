using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class WheelCarController : MonoBehaviour
{
    [SerializeField] private WheelCollider frontLeftCollider, frontRightCollider, rearLeftCollider, rearRightCollider;
    [SerializeField] private Transform frontLeftMesh, frontRightMesh, rearLeftMesh, rearRightMesh;
    
    [SerializeField] private float baseMotorForce = 1800f, brakeForce = 3500f, baseMaxSteerAngle = 32f;

    [SerializeField] private InputActionReference moveAction, brakeAction;

    // Oyuncu arabası seçilen arabanın istatistiklerini kullanır. Rakipte kapalı: kendi baseMotorForce / baseMaxSteerAngle değerlerini kullanır.
    [SerializeField] private bool useSelectedCarStats = true;

    private Rigidbody _rb;
    private Vector2 _moveInput;
    private bool _isBraking;
    private float _currentMotorForce, _currentMaxSteerAngle;
    public float speedFactor {get; private set;}
    public float dynamicSteerAngle {get; private set;} = 1f;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.centerOfMass = new Vector3(0f,-0.1f,0f);
    }

    private void OnEnable()
    {
        if (moveAction != null && moveAction.asset != null) moveAction.asset.Enable();
    }

    private void OnDisable()
    {
        if (moveAction != null && moveAction.asset != null) moveAction.asset.Disable();
    }

    private void Start()
    {
        ApplyCarStat();
    }

    private void Update()
    {
        if (moveAction != null) _moveInput = moveAction.action.ReadValue<Vector2>();
        if (brakeAction != null) _isBraking = brakeAction.action.IsPressed();
    }

    private void FixedUpdate()
    {
        HandleMotor();
        HandleSteering();
        UpdateAllWheelVisuals();
    }

    public void chaserControll(float horMove = 0f, float verMove = 0f, bool aiBrake = false)
    {
        if (moveAction != null && brakeAction != null) return;
        horMove = Mathf.Clamp(horMove, -1f, 1f);
        verMove = Mathf.Clamp(verMove, -1f, 1f);

        _moveInput = new Vector2(horMove, verMove);
        _isBraking = aiBrake;
    }

    private void ApplyCarStat()
    {
        if(useSelectedCarStats && CarSelectionManager.selectedCar != null)
        {
            _currentMotorForce = baseMotorForce * Mathf.Lerp(0.6f,1.5f,CarSelectionManager.selectedCar.speedStat/100);
            _currentMaxSteerAngle = baseMaxSteerAngle * Mathf.Lerp(0.8f,1.3f,CarSelectionManager.selectedCar.handlingStat/100);
        } else
        {
            _currentMotorForce = baseMotorForce;
            _currentMaxSteerAngle = baseMaxSteerAngle;
        }
    }

    private void UpdateAllWheelVisuals() {
        UpdateWheelVisual(frontLeftMesh, frontLeftCollider);
        UpdateWheelVisual(frontRightMesh, frontRightCollider);
        UpdateWheelVisual(rearLeftMesh, rearLeftCollider);
        UpdateWheelVisual(rearRightMesh, rearRightCollider);
    }
    private void UpdateWheelVisual(Transform _wheel, WheelCollider _collider)
    {
        if (_wheel == null || _collider == null) return;

        _collider.GetWorldPose(out Vector3 pos, out Quaternion rot);

        _wheel.position = pos;
        _wheel.rotation = rot;
    }
    private void HandleMotor()
    {
        float motorTorque = _isBraking ? 0f : _moveInput.y * _currentMotorForce;

        rearLeftCollider.motorTorque = motorTorque;
        rearRightCollider.motorTorque = motorTorque;

        float currentBrake = _isBraking ? brakeForce : 0f;
        frontLeftCollider.brakeTorque = currentBrake;
        frontRightCollider.brakeTorque = currentBrake;
        rearLeftCollider.brakeTorque = currentBrake;
        rearRightCollider.brakeTorque = currentBrake;
    }
    private void HandleSteering()
    {
        speedFactor = Mathf.Clamp01(_rb.linearVelocity.magnitude/35f);

        dynamicSteerAngle = Mathf.Lerp(_currentMaxSteerAngle, _currentMaxSteerAngle*0.3f, speedFactor);
        
        frontLeftCollider.steerAngle = dynamicSteerAngle * _moveInput.x;
        frontRightCollider.steerAngle = dynamicSteerAngle * _moveInput.x;
    }
}
