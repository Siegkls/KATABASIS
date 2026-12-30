using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController), typeof(PlayerDash), typeof(PlayerSlide))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Движение")]
    [SerializeField] private float _moveSpeed = 5f;
    [SerializeField] private float _runSpeed = 8f;
    [SerializeField] private float _acceleration = 45f;
    [SerializeField] private float _deceleration = 55f;

    [Header("Прыжок")]
    [SerializeField] private float _jumpSpeed = 8f;
    [SerializeField] private float _gravity = -23f;
    [SerializeField] private float _groundedVelocity = -2f;
    [SerializeField] private float _airAcceleration = 15f;
    [SerializeField] private float _coyoteTime = 0.1f;
    [SerializeField] private float _jumpBufferTime = 0.12f;
    [SerializeField] private float _slideJumpMultiplier = 1.1f;
    [SerializeField] private float _movementSpeedScale = .85f;

    [Header("Прыжок от стены")]
    [SerializeField] private LayerMask _wallMask = ~0;
    [SerializeField, Min(0.01f)] private float _wallReach = 0.24f;
    [SerializeField] private float _wallPush = 8.5f;
    [SerializeField] private float _wallLift = 8.5f;
    [SerializeField, Min(1f)] private float _wallHeightMultiplier = 1.4f;
    [SerializeField] private AudioClip _wallSound;
    private Vector3 _lastNormal;
    private float _steerLock;
    private AudioSource _audio;
    private KatMovementAudio _movementAudio;

    private CharacterController _controller;
    private PlayerDash _dash;
    private PlayerSlide _slide;
    private InputAction _moveAction, _jumpAction;
    private Vector3 _horizontalVelocity;
    private float _verticalVelocity, _coyoteTimer, _jumpBufferTimer;

    public bool IsGrounded => _controller.isGrounded;
    public Vector3 HorizontalVelocity => _horizontalVelocity;

    private void Awake()
    {
        _audio = GetComponent<AudioSource>();
        _movementAudio = gameObject.AddComponent<KatMovementAudio>();
        _controller = GetComponent<CharacterController>();
        _dash = GetComponent<PlayerDash>();
        _slide = GetComponent<PlayerSlide>();
        _moveAction = InputSystem.actions.FindAction("Player/Move", true);
        _jumpAction = InputSystem.actions.FindAction("Player/Jump", true);
    }

    void OnDisable()
    {
        if (_movementAudio) _movementAudio.Slide(false,0f);
    }

    [Header("Соскальзывание с противника")]
    [SerializeField, Min(1f)] private float _slipSpeed = 4.5f;
    private Collider _head;
    private Vector3 _slipDirection;
    private float _slipLeft;

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.normal.y < .28f || _verticalVelocity > 0f) return;
        var enemy = hit.collider.GetComponentInParent<Penitent>();
        if (!enemy || !enemy.isActiveAndEnabled) return;
        Bounds other = hit.collider.bounds;
        if (_controller.bounds.min.y < other.max.y - .48f) return;

        if (_head != hit.collider || _slipLeft <= 0f)
        {
            Vector3 away = Vector3.ProjectOnPlane(_controller.bounds.center-other.center,Vector3.up);
            if (away.sqrMagnitude < .003f) away = Vector3.ProjectOnPlane(_horizontalVelocity, Vector3.up);
            _slipDirection = away.sqrMagnitude > .003f ? away.normalized : transform.right;
        }
        _head = hit.collider;
        _slipLeft = .19f;
    }

    private bool OnEnemy(float dt)
    {
        if (!_head || !_head.enabled || _slipLeft<=0f) return false;
        _slipLeft-=dt;
        Bounds other=_head.bounds;
        if (_controller.bounds.min.y < other.max.y-.53f || _verticalVelocity>0f)
        {
            _slipLeft=0;
            return false;
        }
        return true;
    }

    private PlayerWeapons _recoilSource;

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        _steerLock -= dt;
        Vector2 input = Vector2.ClampMagnitude(_moveAction.ReadValue<Vector2>(), 1f);
        Vector3 wish = transform.right * input.x + transform.forward * input.y;
        bool nearFloor = _slide.ProbeGround();
        bool slipping = OnEnemy(dt);
        bool grounded = !slipping && _verticalVelocity <= 0f && (IsGrounded || nearFloor);
        if (slipping)
        {
            _slide.StopSlide();
            _coyoteTimer = 0f;
        }
        if (grounded) { _lastNormal = Vector3.zero; _steerLock = 0f; }
        Vector3 dash = _dash.GetDashDisplacement(dt);
        bool dashing = dash.sqrMagnitude > 0f;
        _movementAudio.Dash(dashing);

        _slide.HandleSlide(_horizontalVelocity, wish, grounded, dashing, dt);
        if (_slide.IsSliding)
            _horizontalVelocity = _slide.SlideVelocity;
        else
            Accelerate(wish, input.y > 0f, grounded, dt);

        _coyoteTimer = grounded ? _coyoteTime : _coyoteTimer - dt;
        _jumpBufferTimer = _jumpAction.WasPressedThisFrame()
            ? _jumpBufferTime : _jumpBufferTimer - dt;

        if (grounded) _verticalVelocity = _groundedVelocity;
        bool sliding = _slide.IsSliding;
        if (_jumpBufferTimer > 0f && _coyoteTimer > 0f && _slide.TryStandUp())
        {
            if (sliding) _horizontalVelocity = Vector3.ClampMagnitude(_horizontalVelocity, _runSpeed * _movementSpeedScale);
            _verticalVelocity = _jumpSpeed;
            _movementAudio.Jump();
            _jumpBufferTimer = _coyoteTimer = 0f;
            grounded = false;
        }

        // Повторное нажатие Space в воздухе. Рывок сохраняет приоритет.
        if (!grounded && !dashing && _jumpBufferTimer > 0f && _steerLock <= 0f
            && FindWall(out Vector3 normal) && _slide.TryStandUp())
        {
            Vector3 tangent = Vector3.ProjectOnPlane(_horizontalVelocity, normal);
            _horizontalVelocity = normal * _wallPush + Vector3.ClampMagnitude(tangent, 5f);
            _verticalVelocity = _wallLift * Mathf.Sqrt(_wallHeightMultiplier);
            _lastNormal = normal;
            _steerLock = 0.17f;
            _jumpBufferTimer = _coyoteTimer = 0f;
            _movementAudio.WallJump();
        }

        _verticalVelocity += _gravity * dt;
        Vector3 step = dashing ? dash : _horizontalVelocity * dt;
        if (slipping && !dashing)
        {
            // Keep tangential steering, but holding a direction cannot pin the player on the crown.
            float outward=Vector3.Dot(_horizontalVelocity,_slipDirection);
            step+=_slipDirection*(Mathf.Max(0f,_slipSpeed-outward)*dt);
        }
        step.y = _verticalVelocity * dt;
        if (!grounded && sliding && _verticalVelocity <= 0f)
            step.y = Mathf.Min(step.y, -_horizontalVelocity.magnitude * .5f * dt);
        if (grounded && nearFloor)
        {
            if (_slide.IsSliding)
                step.y = Mathf.Min(step.y, (_slide.GetSlopeVelocity() - 0.5f) * dt);
            step.y -= _slide.GroundGap;
        }

        if (!_recoilSource) _recoilSource = GetComponentInChildren<PlayerWeapons>(true);
        if (_recoilSource) step += _recoilSource.ConsumeRecoil(dt);
        CollisionFlags flags = _controller.Move(step);
        if (slipping && !dashing && (flags & CollisionFlags.Sides)!=0 &&
            Vector3.Dot(_controller.velocity,_slipDirection)<.5f)
            _slipDirection=Vector3.Cross(Vector3.up,_slipDirection);
        _movementAudio.Slide(_slide.IsSliding && !dashing, _slide.SlideVelocity.magnitude);
        if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
            _verticalVelocity = 0f;
    }

    private bool FindWall(out Vector3 normal)
    {
        normal = Vector3.zero;
        Vector3 origin = transform.TransformPoint(_controller.center);
        float distance = _controller.radius + _wallReach;
        for (int i = 0; i < 12; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, 30f * i, 0f) * transform.forward;
            if (!Physics.Raycast(origin, dir, out RaycastHit hit, distance,
                _wallMask, QueryTriggerInteraction.Ignore)) continue;
            if (hit.collider.transform.IsChildOf(transform) || Mathf.Abs(hit.normal.y) > 0.18f ||
                hit.collider.GetComponentInParent<Penitent>())
                continue;
            Vector3 n = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
            // Параллельные участки одной стороны считаем одной стеной.
            if (Vector3.Dot(n, _lastNormal) > 0.65f) continue;
            normal = n;
            distance = hit.distance;
        }
        return normal.sqrMagnitude > 0.5f;
    }

    private void Accelerate(Vector3 wish, bool forward, bool grounded, float dt)
    {
        float speed = (_slide.IsCrouching ? _slide.CrouchSpeed : (forward ? _runSpeed : _moveSpeed)) * _movementSpeedScale;
        bool hasInput = wish.sqrMagnitude > 0f;
        if (grounded)
        {
            float rate = hasInput ? _acceleration : _deceleration;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, wish * speed, rate * dt);
        }
        else if (hasInput && _steerLock <= 0f)
        {
            float airSpeed = speed;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity,
                wish * airSpeed, _airAcceleration * dt);
        }
    }
}