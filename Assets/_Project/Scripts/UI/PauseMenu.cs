
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class PauseMenu : MonoBehaviour
{
    [Header("Игрок")]
    [SerializeField] private PlayerLook playerLook;

    [Header("Настройки по умолчанию")]
    [SerializeField] private float defaultVolume = 1f;
    [SerializeField] private float defaultSensitivity = 0.04f;

    public static bool IsPaused { get; private set; }

    private float volume;
    private float sensitivity;
    private float previousTimeScale = 1f;

    private GUIStyle titleStyle;
    private GUIStyle subtitleStyle;
    private GUIStyle labelStyle;
    private GUIStyle buttonStyle;

    private Texture2D background;
    private Texture2D panel;
    private Texture2D buttonNormal;
    private Texture2D buttonHover;

    private readonly Color gold =
        new Color(0.85f, 0.71f, 0.47f);

    private void Start()
    {
        if (!playerLook)
            playerLook = FindFirstObjectByType<PlayerLook>();

        volume = Mathf.Clamp01(
            PlayerPrefs.GetFloat("MasterVolume", defaultVolume)
        );

        sensitivity = PlayerPrefs.GetFloat(
            "MouseSensitivity",
            playerLook ? playerLook.Sensitivity : defaultSensitivity
        );

        ApplySettings();
    }

    private void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (IsPaused)
                Resume();
            else
                Pause();
        }
    }

    public void Pause()
    {
        if (IsPaused) return;

        previousTimeScale = Time.timeScale;
        IsPaused = true;

        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Resume()
    {
        if (!IsPaused) return;

        SaveSettings();

        IsPaused = false;
        Time.timeScale = previousTimeScale;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void ApplySettings()
    {
        AudioListener.volume = volume;

        if (playerLook)
            playerLook.SetSensitivity(sensitivity);
    }

    private void SaveSettings()
    {
        PlayerPrefs.SetFloat("MasterVolume", volume);
        PlayerPrefs.SetFloat("MouseSensitivity", sensitivity);
        PlayerPrefs.Save();
    }

    private void ResetSettings()
    {
        volume = defaultVolume;
        sensitivity = defaultSensitivity;

        ApplySettings();
        SaveSettings();
    }

    private Texture2D MakeTexture(Color color)
    {
        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    private void CreateStyles()
    {
        if (titleStyle != null) return;

        background = MakeTexture(
            new Color(0f, 0f, 0f, 0.8f)
        );

        panel = MakeTexture(
            new Color(0.075f, 0.075f, 0.085f, 1f)
        );

        buttonNormal = MakeTexture(
            new Color(0.14f, 0.13f, 0.12f)
        );

        buttonHover = MakeTexture(
            new Color(0.27f, 0.22f, 0.15f)
        );

        titleStyle = new GUIStyle(GUI.skin.label);
        titleStyle.fontSize = 42;
        titleStyle.fontStyle = FontStyle.Bold;
        titleStyle.alignment = TextAnchor.MiddleCenter;
        titleStyle.normal.textColor = gold;

        subtitleStyle = new GUIStyle(GUI.skin.label);
        subtitleStyle.fontSize = 13;
        subtitleStyle.alignment = TextAnchor.MiddleCenter;
        subtitleStyle.normal.textColor = Color.gray;

        labelStyle = new GUIStyle(GUI.skin.label);
        labelStyle.fontSize = 17;
        labelStyle.normal.textColor = gold;

        buttonStyle = new GUIStyle(GUI.skin.button);
        buttonStyle.fontSize = 17;
        buttonStyle.fontStyle = FontStyle.Bold;

        buttonStyle.normal.background = buttonNormal;
        buttonStyle.hover.background = buttonHover;
        buttonStyle.active.background = buttonHover;

        buttonStyle.normal.textColor = gold;
        buttonStyle.hover.textColor = Color.white;
        buttonStyle.active.textColor = Color.white;
    }

    private void OnGUI()
    {
        if (!IsPaused) return;

        CreateStyles();

        GUI.depth = -1000;

        GUI.DrawTexture(
            new Rect(0, 0, Screen.width, Screen.height),
            background
        );

        Matrix4x4 oldMatrix = GUI.matrix;

        float scale = Mathf.Min(
            Screen.width / 600f,
            Screen.height / 640f
        );

        scale = Mathf.Min(scale, 1.5f);

        GUI.matrix = Matrix4x4.TRS(
            new Vector3(
                Screen.width / 2f - 250f * scale,
                Screen.height / 2f - 280f * scale,
                0f
            ),
            Quaternion.identity,
            new Vector3(scale, scale, 1f)
        );

        GUI.DrawTexture(
            new Rect(0, 0, 500, 560),
            panel
        );

        GUI.Label(
            new Rect(0, 20, 500, 60),
            "P A U S E D",
            titleStyle
        );

        GUI.Label(
            new Rect(0, 80, 500, 25),
            "G A M E   S E T T I N G S",
            subtitleStyle
        );

        // Громкость
        GUI.Label(
            new Rect(40, 130, 420, 30),
            "MASTER VOLUME    " +
            Mathf.RoundToInt(volume * 100f) + "%",
            labelStyle
        );

        float newVolume = GUI.HorizontalSlider(
            new Rect(40, 170, 420, 25),
            volume, 0f, 1f
        );

        // Чувствительность
        GUI.Label(
            new Rect(40, 215, 420, 30),
            "MOUSE SENSITIVITY    " +
            sensitivity.ToString("F3"),
            labelStyle
        );

        float newSensitivity = GUI.HorizontalSlider(
            new Rect(40, 255, 420, 25),
            sensitivity, 0.005f, 0.2f
        );

        if (newVolume != volume ||
            newSensitivity != sensitivity)
        {
            volume = newVolume;
            sensitivity = newSensitivity;

            ApplySettings();
        }

        // Кнопки
        if (GUI.Button(
            new Rect(40, 320, 420, 50),
            "RESUME GAME",
            buttonStyle))
        {
            Resume();
        }

        if (GUI.Button(
            new Rect(40, 385, 420, 50),
            "RESET SETTINGS",
            buttonStyle))
        {
            ResetSettings();
        }

        if (GUI.Button(
            new Rect(40, 450, 420, 50),
            "QUIT GAME",
            buttonStyle))
        {
            SaveSettings();

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        GUI.Label(
            new Rect(0, 520, 500, 25),
            "ESC - RESUME",
            subtitleStyle
        );

        GUI.matrix = oldMatrix;
    }

    private void OnDestroy()
    {
        if (IsPaused)
        {
            Time.timeScale = previousTimeScale;
            IsPaused = false;
        }

        if (background) Destroy(background);
        if (panel) Destroy(panel);
        if (buttonNormal) Destroy(buttonNormal);
        if (buttonHover) Destroy(buttonHover);
    }
}