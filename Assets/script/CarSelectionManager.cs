using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CarSelectionManager : MonoBehaviour
{
    [SerializeField] private List<CarData> availableCars;
    [SerializeField] private Transform previewSpawnPoint;
    [SerializeField] private float rotationSpeed = 25f;

    [SerializeField] private TextMeshProUGUI carNameText;
    [SerializeField] private Slider speedSlider;
    [SerializeField] private Slider handlingSlider;

    [SerializeField] private Button nextButton;
    [SerializeField] private Button prevButton;
    [SerializeField] private Button startButton;

    [SerializeField] private string gameSceneName = "GameScene";

    [SerializeField] private InputActionReference navigateAction;
    [SerializeField] private InputActionReference submitAction;

    private int _currentIndex=0;
    private GameObject _currentPreviewInstance;

    public static CarData selectedCar {get; private set;}

    private void OnEnable()
    {
        nextButton.onClick.AddListener(NextCar);
        prevButton.onClick.AddListener(PrevCar);
        startButton.onClick.AddListener(StartGame);

        if (navigateAction != null)
        {
            navigateAction.action.Enable();
            navigateAction.action.performed += OnNavigatePerformed;
        }

        if (submitAction != null)
        {
            submitAction.action.Enable();
            submitAction.action.performed += OnSubmitPerformed;
        }
    }
    private void OnDisable()
    {
        nextButton.onClick.RemoveListener(NextCar);
        prevButton.onClick.RemoveListener(PrevCar);
        startButton.onClick.RemoveListener(StartGame);

        if (navigateAction != null)
        {
            navigateAction.action.Enable();
            navigateAction.action.performed -= OnNavigatePerformed;
        }

        if (submitAction != null)
        {
            submitAction.action.Enable();
            submitAction.action.performed -= OnSubmitPerformed;
        }
    }

    private void Start()
    {
        if (availableCars == null || availableCars.Count == 0)
        {
            Debug.LogError("Car error list is empty!");
            return;
        }
    
    _currentIndex = PlayerPrefs.GetInt("SelectedCarIndex",0);

    if (_currentIndex >= availableCars.Count) _currentIndex = 0;
    UpdateCarDisplay();
    }

    private void Update()
    {
        if(_currentPreviewInstance != null)
        {
            _currentPreviewInstance.transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime);
        }
    }

    private void OnNavigatePerformed(InputAction.CallbackContext context)
    {
        Vector2 input = context.ReadValue<Vector2>();

        if (input.x > 0.5f) NextCar();
        else if (input.x < -0.5f) PrevCar();
    }

    private void OnSubmitPerformed(InputAction.CallbackContext context)
    {
        StartGame();
    }

    public void NextCar()
    {
        _currentIndex = (_currentIndex + 1) % availableCars.Count;
        UpdateCarDisplay();
    }

    public void PrevCar()
    {
        _currentIndex--;
        _currentIndex = _currentIndex < 0 ? availableCars.Count - 1 : _currentIndex;
        UpdateCarDisplay();
    }

    public void StartGame()
    {
        PlayerPrefs.SetInt("SelectedCarIndex", _currentIndex);
        SceneManager.LoadScene(gameSceneName);
        
    }
    
    public void UpdateCarDisplay()
    {
        selectedCar = availableCars[_currentIndex];
        
        carNameText.text = selectedCar.carName;
        speedSlider.value = selectedCar.speedStat / 100f;
        handlingSlider.value = selectedCar.handlingStat / 100f;

        if (_currentPreviewInstance != null) Destroy(_currentPreviewInstance);
        if (selectedCar.menuPreviewPrefab != null)
        {
            _currentPreviewInstance = Instantiate(selectedCar.menuPreviewPrefab, previewSpawnPoint.position,previewSpawnPoint.rotation, previewSpawnPoint);
        }
    }
}
