using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerDash : MonoBehaviour
{
    [Header("Рывок")]
    [SerializeField] private float _dashDistance = 3.5f;
    [SerializeField] private float _dashDuration = 0.15f;
    [SerializeField] private float _dashCooldown = 0.8f;

    private CharacterController _controller;

    private InputAction _dashAction;
    private InputAction _moveAction;

    private Vector3 _dashDirection;

    private float _dashTimer;
    private float _cooldownTimer;

    private bool _usedAirDash;

    public bool IsDashing => _dashTimer > 0f;
    public bool CanDash => _cooldownTimer <= 0f && !IsDashing;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();

        _dashAction = InputSystem.actions.FindAction("Player/Dash", true);
        _moveAction = InputSystem.actions.FindAction("Player/Move", true);
    }

    public Vector3 GetDashDisplacement(float deltaTime)
    {
        _cooldownTimer = Mathf.Max(0f, _cooldownTimer - deltaTime);

        if (_controller.isGrounded)
            _usedAirDash = false;

        if (_dashAction.WasPressedThisFrame() && CanDash)
        {
            if (_controller.isGrounded || !_usedAirDash)
                StartDash();
        }

        if (!IsDashing)
            return Vector3.zero;

        float step = Mathf.Min(deltaTime, _dashTimer);

        _dashTimer -= step;

        return _dashDirection * (_dashDistance / _dashDuration) * step;
    }

    private void StartDash()
    {
        Vector2 input = _moveAction.ReadValue<Vector2>();

        Vector3 direction =
            transform.right * input.x +
            transform.forward * input.y;

        _dashDirection = direction.sqrMagnitude > 0.01f
            ? direction.normalized
            : transform.forward;

        _dashTimer = _dashDuration;
        _cooldownTimer = _dashCooldown;

        if (!_controller.isGrounded)
            _usedAirDash = true;
    }
}