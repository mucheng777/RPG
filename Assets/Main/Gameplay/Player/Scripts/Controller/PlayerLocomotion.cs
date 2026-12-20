using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 角色移动控制（极简版）。
/// 起步/停步动画过渡已从 Animator Controller 删除，
/// 所以 OnStartMoving/OnStopMoving 事件、停步锁、SetStopAnimating 全部移除。
/// </summary>
public class PlayerLocomotion : MonoBehaviour
{
    private CharacterController _controller;
    private Transform _cameraTransform;

    [Header("移动")]
    [Tooltip("移动速度（只有一个档位：跑）")]
    public float moveSpeed = 6f;
    public float rotationSmoothTime = 0.15f;
    public float gravity = -9.81f;

    private Vector2 _moveInput;

    private float _targetRot;
    private float _rotationVelocity;
    private float _verticalVelocity;
    private float _cachedCameraYaw;

    void Awake()
    {
        _controller = GetComponent<CharacterController>();

        if (_cameraTransform == null)
        {
            var mainCam = Camera.main;
            if (mainCam != null)
                _cameraTransform = mainCam.transform;
        }
    }

    public void SetMoveInput(Vector2 input) => _moveInput = input;

    public bool IsMoving => _moveInput != Vector2.zero;
    public float MoveSpeed => moveSpeed;

    public void UpdateLocomotion()
    {
        CacheCameraYaw();
        GroundCheck();
        ApplyGravity();

        Vector3 finalMove = Vector3.zero;

        if (IsMoving)
        {
            Rotate();
            finalMove += GetHorizontalMove();
        }
        else
        {
            _targetRot = transform.eulerAngles.y;
        }

        finalMove.y = _verticalVelocity;

        _controller.Move(finalMove * Time.deltaTime);
    }

    private void CacheCameraYaw()
    {
        if (_cameraTransform != null)
            _cachedCameraYaw = _cameraTransform.eulerAngles.y;
        else
            _cachedCameraYaw = transform.eulerAngles.y;
    }

    private Vector3 GetHorizontalMove()
    {
        Vector3 inputDir = new Vector3(_moveInput.x, 0f, _moveInput.y).normalized;
        Vector3 moveDir = Quaternion.Euler(0f, _cachedCameraYaw, 0f) * inputDir;
        return moveDir * moveSpeed;
    }

    void Rotate()
    {
        Vector3 inputDir = new Vector3(_moveInput.x, 0f, _moveInput.y).normalized;
        _targetRot = Mathf.Atan2(inputDir.x, inputDir.z) * Mathf.Rad2Deg + _cachedCameraYaw;
        float rot = Mathf.SmoothDampAngle(transform.eulerAngles.y, _targetRot, ref _rotationVelocity, rotationSmoothTime);
        transform.rotation = Quaternion.Euler(0f, rot, 0f);
    }

    void GroundCheck()
    {
        if (_controller.isGrounded && _verticalVelocity < 0)
            _verticalVelocity = -2f;
    }

    void ApplyGravity()
    {
        _verticalVelocity += gravity * Time.deltaTime;
    }
}
