using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerSlide : MonoBehaviour
{
    [Header("Приседание")]
    [SerializeField] private float _crouchHeight = 1f;
    [SerializeField] private float _crouchSpeed = 2.8f;

    [Header("Камера")]
    [SerializeField] private Transform _cameraTransform;
    [SerializeField] private float _crouchCameraHeight = 0.8f;
    [SerializeField] private float _cameraSmoothness = 14f;

    [Header("Подкат")]
    [SerializeField] private float _slideSpeed = 13f;
    [SerializeField] private float _maxSlideSpeed = 24f;
    [SerializeField] private float _minStartSpeed = 4f;
    [SerializeField] private float _minSlideSpeed = 3f;
    [SerializeField] private float _slideFriction = 14f;
    [SerializeField, Range(.1f,1f)] private float _slideFrictionScale = .75f;
    [SerializeField] private float _slideCooldown = 0.7f;

    [Header("Скольжение по склонам")]
    [SerializeField] private float _slopeAcceleration = 48f;
    [SerializeField] private LayerMask _groundMask = ~0;
    [SerializeField, Min(0.01f)] private float _groundSnap = 0.15f;
    [SerializeField, Min(0.01f)] private float _slideBuffer = 0.22f;

    private CharacterController _controller;
    private InputAction _slideAction;
    private float _standingHeight, _standingCameraHeight;
    private Vector3 _standingCenter;
    [SerializeField, Range(0f,.15f)] private float _crestGrace = .085f;
    private float _cooldownTimer, _request, _offGround;
    private Vector3 _normal = Vector3.up;
    private readonly Collider[] _overlaps = new Collider[16];
    private readonly RaycastHit[] _hits = new RaycastHit[16];

    public bool IsSliding { get; private set; }
    public bool IsCrouching { get; private set; }
    public float CrouchSpeed => _crouchSpeed;
    public Vector3 SlideVelocity { get; private set; }
    public float GroundGap { get; private set; }

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _slideAction = InputSystem.actions.FindAction("Player/Slide", true);
        _standingHeight = _controller.height;
        _standingCenter = _controller.center;
        if (!_cameraTransform) _cameraTransform = GetComponentInChildren<Camera>()?.transform;
        if (_cameraTransform) _standingCameraHeight = _cameraTransform.localPosition.y;
    }

    // Дистанция до пола с поправкой на закругление нижней части капсулы.
    public bool ProbeGround()
    {
        _normal = Vector3.up;
        GroundGap = 0f;
        Vector3 feet = transform.TransformPoint(_controller.center)
                     - Vector3.up * (_controller.height * 0.5f);
        float radius = _controller.radius;
        Vector3 origin = feet + Vector3.up * radius;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, _hits,
            radius + _groundSnap, _groundMask, QueryTriggerInteraction.Ignore);
        float closest = float.PositiveInfinity;
        float limit = Mathf.Cos(_controller.slopeLimit * Mathf.Deg2Rad);
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = _hits[i];
            if (h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<Penitent>() || h.normal.y < limit ||
                h.normal.y < 0.1f || h.distance >= closest) continue;
            closest = h.distance;
            _normal = h.normal;
        }
        if (float.IsInfinity(closest)) return false;
        GroundGap = Mathf.Max(0f, closest - radius / _normal.y);
        return GroundGap <= _groundSnap;
    }

    public void HandleSlide(Vector3 velocity, Vector3 wish, bool grounded, bool dashing, float dt)
    {
        _cooldownTimer = Mathf.Max(0f, _cooldownTimer - dt);
        _request = Mathf.Max(0f, _request - dt);
        if (dashing)
        {
            StopSlide();
            if (IsCrouching && CanStandUp()) SetCrouch(false);
            return;
        }

        bool moving = wish.sqrMagnitude > 0.04f;
        bool fast = velocity.sqrMagnitude >= _minStartSpeed * _minStartSpeed;
        _offGround = grounded ? 0f : _offGround + dt;
        // Queue the press on a crest or just before landing. Only start on solid ground.
        if (_slideAction.WasPressedThisFrame() && !IsSliding)
            _request = moving || fast ? _slideBuffer : 0.08f;
        if (!moving && !fast && !_slideAction.IsPressed()) _request = 0f;

        if (IsSliding && !grounded && _offGround > _crestGrace) StopSlide();

        // Подкат требует предварительного разгона и ввода направления.
        if (!IsSliding && _request > 0f && grounded && _cooldownTimer <= 0f && fast && moving)
        {
            Vector3 direction = wish.normalized;
            float speed = Mathf.Max(_slideSpeed, Vector3.Dot(velocity, direction));
            SlideVelocity = direction * Mathf.Min(speed, _maxSlideSpeed);
            _request = 0f;
            _cooldownTimer = _slideCooldown;
            IsSliding = true;
        }

        if (IsSliding)
        {
            Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, _normal);
            downhill.y = 0f;
            Vector3 v = Vector3.MoveTowards(SlideVelocity, Vector3.zero, _slideFriction * _slideFrictionScale * dt);
            SlideVelocity = Vector3.ClampMagnitude(v + downhill * (_slopeAcceleration * dt),
                _maxSlideSpeed);
            if (SlideVelocity.magnitude < _minSlideSpeed) StopSlide();
        }

        // Crouching too early caps speed below the threshold when W and Slide are pressed together.
        bool windingUp = _request > 0f && moving && !fast && _cooldownTimer <= 0f;
        if (IsSliding || (_slideAction.IsPressed() && !windingUp)) SetCrouch(true);
        else if (IsCrouching && CanStandUp()) SetCrouch(false);
    }

    public float GetSlopeVelocity()
    {
        return -Vector3.Dot(_normal, SlideVelocity) / Mathf.Max(_normal.y, 0.1f);
    }

    public void StopSlide()
    {
        if (IsSliding) _cooldownTimer = Mathf.Max(_cooldownTimer, .35f);
        IsSliding = false;
        _request = 0f;
    }

    public bool TryStandUp()
    {
        if (IsCrouching && !CanStandUp()) return false;
        StopSlide();
        SetCrouch(false);
        return true;
    }

    private bool CanStandUp()
    {
        float r = _controller.radius;
        Vector3 feet = transform.TransformPoint(_standingCenter) - Vector3.up * (_standingHeight / 2f);
        Vector3 bottom = feet + Vector3.up * (_controller.height - r);
        Vector3 top = feet + Vector3.up * (_standingHeight - r);
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, r - 0.02f,
            _overlaps, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!_overlaps[i].transform.IsChildOf(transform)) return false;
        return count < _overlaps.Length;
    }

    private void SetCrouch(bool value)
    {
        if (IsCrouching == value) return;
        IsCrouching = value;
        float h = value ? Mathf.Clamp(_crouchHeight, 2f * _controller.radius, _standingHeight)
                        : _standingHeight;
        _controller.height = h;
        _controller.center = _standingCenter - Vector3.up * ((_standingHeight - h) * 0.5f);
    }

    private void LateUpdate()
    {
        if (!_cameraTransform) return;
        Vector3 p = _cameraTransform.localPosition;
        p.y = Mathf.Lerp(p.y, IsCrouching ? _crouchCameraHeight : _standingCameraHeight,
            1f - Mathf.Exp(-_cameraSmoothness * Time.deltaTime));
        _cameraTransform.localPosition = p;
    }
}