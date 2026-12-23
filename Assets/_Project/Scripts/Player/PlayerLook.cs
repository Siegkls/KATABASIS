
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerLook : MonoBehaviour
{
    [Header("Камера")]
    [SerializeField] private Transform _cameraTransform;

    [Header("Чувствительность")]
    [SerializeField] private float _sensitivity = 0.04f;
    [SerializeField] private float _maxLookAngle = 89f;

    private InputAction _lookAction;
    private float _pitch;

    public float Sensitivity => _sensitivity;

    private void Awake()
    {
        _lookAction = InputSystem.actions.FindAction(
            "Player/Look", true
        );

        _sensitivity = PlayerPrefs.GetFloat(
            "MouseSensitivity", _sensitivity
        );
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void SetSensitivity(float value)
    {
        _sensitivity = Mathf.Clamp(value, 0.005f, 0.2f);
        PlayerPrefs.SetFloat("MouseSensitivity", _sensitivity);
    }

    private void Update()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        if (Time.timeScale == 0f)
            return;

        Vector2 look = _lookAction.ReadValue<Vector2>();

        transform.Rotate(
            Vector3.up * look.x * _sensitivity
        );

        _pitch -= look.y * _sensitivity;

        _pitch = Mathf.Clamp(
            _pitch, -_maxLookAngle, _maxLookAngle
        );

        _cameraTransform.localRotation =
            Quaternion.Euler(_pitch, 0f, 0f);
    }
}