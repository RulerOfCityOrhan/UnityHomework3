using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Oyun arayüzü: sol üstte can barı + hayatta kalma süresi, sağ üstte ayar (duraklat) tuşu,
// Pause-End paneli (Devam/Restart + Main Menu + Lost yazısı).
// Inspector'da alanlar boş bırakılırsa Canvas altındaki nesneler isimlerinden bulunur:
// "Pause-End", "Lost", "Con-Rest", "MainMenu".
public class GameUI : MonoBehaviour
{
    [Header("Pause-End paneli (boşsa isimle bulunur)")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private TMP_Text lostText;
    [SerializeField] private Button continueRestartButton;
    [SerializeField] private Button mainMenuButton;

    [Header("Yazılar")]
    [SerializeField] private string continueLabel = "Continue";
    [SerializeField] private string restartLabel = "Restart";
    [SerializeField] private string mainMenuLabel = "Main Menu";
    [SerializeField] private string lostMessage = "You Lost";

    [Header("Sahneler")]
    [SerializeField] private string mainMenuScene = "CarSelectionScene";

    [Header("HUD (sol üst)")]
    [SerializeField] private Vector2 healthBarSize = new Vector2(320f, 28f);
    [SerializeField] private Color healthFullColor = new Color(0.2f, 0.85f, 0.3f);
    [SerializeField] private Color healthEmptyColor = new Color(0.9f, 0.15f, 0.15f);

    public float SurvivalTime { get; private set; }
    public bool IsPaused { get; private set; }
    public bool IsLost { get; private set; }

    private PlayerHealth _health;
    private RectTransform _healthFill;
    private Image _healthFillImage;
    private TMP_Text _timerText;
    private GameObject _settingsButton;

    private void Awake()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        FindReferences();
        BuildHud();
        BuildSettingsButton();

        if (continueRestartButton != null) continueRestartButton.onClick.AddListener(OnContinueRestart);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnMainMenu);

        SetButtonLabel(mainMenuButton, mainMenuLabel);
        ClearLostText();
        if (pausePanel != null) pausePanel.SetActive(false);
    }

    /// <summary>GameSceneInitializer oyuncuyu oluşturunca çağırır.</summary>
    public void SetPlayer(PlayerHealth health)
    {
        if (_health != null)
        {
            _health.OnHealthChanged -= UpdateHealthBar;
            _health.OnDied -= Lose;
        }
        _health = health;
        if (_health == null) return;
        _health.OnHealthChanged += UpdateHealthBar;
        _health.OnDied += Lose;
        UpdateHealthBar(_health.Health, _health.MaxHealth);
    }

    private void Update()
    {
        bool pausePressed = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                         || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
        if (pausePressed) TogglePause();

        if (!IsPaused && !IsLost)
        {
            SurvivalTime += Time.deltaTime;
            if (_timerText != null)
            {
                int total = Mathf.FloorToInt(SurvivalTime);
                _timerText.text = $"Süre: {total / 60:00}:{total % 60:00}";
            }
        }
    }

    // ---------- Durumlar ----------

    public void TogglePause()
    {
        if (IsLost) return; // kaybedince sadece Restart / Main Menu
        if (IsPaused) Resume();
        else Pause();
    }

    private void Pause()
    {
        IsPaused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        ClearLostText();
        SetButtonLabel(continueRestartButton, continueLabel);
        if (pausePanel != null) pausePanel.SetActive(true);
    }

    private void Resume()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (pausePanel != null) pausePanel.SetActive(false);
    }

    private void Lose()
    {
        if (IsLost) return;
        IsLost = true;
        IsPaused = false;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        SetButtonLabel(continueRestartButton, restartLabel);
        if (_settingsButton != null) _settingsButton.SetActive(false); // kaybedince sadece Restart / Main Menu
        if (lostText != null) lostText.text = lostMessage;
        if (pausePanel != null) pausePanel.SetActive(true);
    }

    // ---------- Butonlar ----------

    private void OnContinueRestart()
    {
        ClearLostText();
        if (IsLost)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
        else
        {
            Resume();
        }
    }

    private void OnMainMenu()
    {
        ClearLostText();
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(mainMenuScene);
    }

    private void OnSettingsButton()
    {
        ClearLostText();
        TogglePause();
    }

    private void ClearLostText()
    {
        if (lostText != null) lostText.text = "";
    }

    // ---------- HUD ----------

    private void UpdateHealthBar(float health, float max)
    {
        float t = max > 0f ? Mathf.Clamp01(health / max) : 0f;
        if (_healthFill != null) _healthFill.anchorMax = new Vector2(t, 1f);
        if (_healthFillImage != null) _healthFillImage.color = Color.Lerp(healthEmptyColor, healthFullColor, t);
    }

    private void BuildHud()
    {
        // Can barı: arka plan + dolgu (dolgunun genişliği anchorMax.x ile ayarlanır)
        RectTransform bg = CreateRect("HealthBar", transform);
        bg.anchorMin = bg.anchorMax = bg.pivot = new Vector2(0f, 1f);
        bg.anchoredPosition = new Vector2(30f, -30f);
        bg.sizeDelta = healthBarSize;
        bg.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        _healthFill = CreateRect("Fill", bg);
        _healthFill.anchorMin = Vector2.zero;
        _healthFill.anchorMax = Vector2.one;
        _healthFill.offsetMin = new Vector2(3f, 3f);
        _healthFill.offsetMax = new Vector2(-3f, -3f);
        _healthFillImage = _healthFill.gameObject.AddComponent<Image>();
        _healthFillImage.color = healthFullColor;
        _healthFillImage.raycastTarget = false;
        bg.GetComponent<Image>().raycastTarget = false;

        // Süre yazısı (can barının altında)
        RectTransform timer = CreateRect("SurvivalTimer", transform);
        timer.anchorMin = timer.anchorMax = timer.pivot = new Vector2(0f, 1f);
        timer.anchoredPosition = new Vector2(30f, -30f - healthBarSize.y - 10f);
        timer.sizeDelta = new Vector2(400f, 50f);
        _timerText = timer.gameObject.AddComponent<TextMeshProUGUI>();
        _timerText.fontSize = 36f;
        _timerText.alignment = TextAlignmentOptions.TopLeft;
        _timerText.raycastTarget = false;
        _timerText.text = "Süre: 00:00";

        // Panel ve diğer UI'nin üstünde kalmasın diye HUD en başa (en alta çizilir)
        timer.SetAsFirstSibling();
        bg.SetAsFirstSibling();
    }

    private void BuildSettingsButton()
    {
        RectTransform r = CreateRect("SettingsButton", transform);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 1f);
        r.anchoredPosition = new Vector2(-30f, -30f);
        r.sizeDelta = new Vector2(80f, 80f);
        Image img = r.gameObject.AddComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.55f);
        Button b = r.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(OnSettingsButton);
        _settingsButton = r.gameObject;

        RectTransform label = CreateRect("Text", r);
        label.anchorMin = Vector2.zero;
        label.anchorMax = Vector2.one;
        label.offsetMin = label.offsetMax = Vector2.zero;
        TextMeshProUGUI t = label.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = "II";
        t.fontSize = 40f;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform r = go.GetComponent<RectTransform>();
        r.SetParent(parent, false);
        return r;
    }

    // ---------- Referanslar ----------

    private void FindReferences()
    {
        if (pausePanel == null)
        {
            Transform p = FindDeep(transform, "Pause-End");
            if (p != null) pausePanel = p.gameObject;
        }
        Transform root = pausePanel != null ? pausePanel.transform : transform;

        if (lostText == null)
        {
            Transform t = FindDeep(root, "Lost");
            if (t != null) lostText = t.GetComponent<TMP_Text>();
        }
        if (continueRestartButton == null)
        {
            Transform t = FindDeep(root, "Con-Rest");
            if (t != null) continueRestartButton = t.GetComponent<Button>();
        }
        if (mainMenuButton == null)
        {
            Transform t = FindDeep(root, "MainMenu");
            if (t != null) mainMenuButton = t.GetComponent<Button>();
        }

        if (pausePanel == null) Debug.LogWarning("GameUI: 'Pause-End' paneli bulunamadı.");
        if (lostText == null) Debug.LogWarning("GameUI: 'Lost' yazısı bulunamadı.");
        if (continueRestartButton == null) Debug.LogWarning("GameUI: 'Con-Rest' butonu bulunamadı.");
        if (mainMenuButton == null) Debug.LogWarning("GameUI: 'MainMenu' butonu bulunamadı.");
    }

    // Pasif (SetActive false) çocukları da bulur
    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            Transform found = FindDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }

    private void SetButtonLabel(Button button, string label)
    {
        if (button == null) return;
        TMP_Text t = button.GetComponentInChildren<TMP_Text>(true);
        if (t != null) t.text = label;
    }
}
