using System;
using Godot;
using Petra.Characters.Petra.Components;
using Petra.Objects.Guns.Scripts;
using Petra.Static;
using Petra.Types;

namespace Petra.Characters.Petra;

internal sealed partial class PetraChar : CharacterBody3D, IDamageable
{
  internal event Action<int>? HealthChanged;
  internal event Action<float>? StaminaChanged;
  internal event Action? AdrenalineDeath;
  internal event Action? AdrenalineDeathAverted;
  internal event Action? Died;
  internal Action? Fallen;
  
  internal enum PetraState { Idle, Running, Crouching, Sliding, Dead }
  internal PetraState CurrentState;
  private bool _swinging;

  [Export] private PetraCamera _camera = null!;
  [Export] private RayCast3D _slideCast = null!;
  [Export] private RayCast3D _hipsClimbCast = null!;
  [Export] private RayCast3D _chestClimbCast = null!;
  [Export] internal GunsWrapper GunsWrapper = null!;
  [Export] private AudioStreamPlayer3D _gruntPlayer = null!;
  [Export] private RayCast3D _deathRaycast = null!;

  internal Marker3D TorsoMarker = null!;
  [Export] private Marker3D _standingTorsoMarker = null!;
  [Export] private Marker3D _crouchingTorsoMarker = null!;
  [Export] internal Marker3D HeadPoint = null!;

  [Export] private ShapeCast3D _hookCast = null!;
  [Export] private Rope _rope = null!;
  private Vector3 _hookPos;

  [Export] private AnimationPlayer _healAnimPlayer = null!;

  [Export] private int _maxHealth = 100;
  internal int Health;
  [Export] private float _maxStamina = 100f;
  internal float Stamina;
  [Export] private float _staminaSpendRate = 25f;
  
  [Export] private float _walkSpeed = 5f;
  [Export] private float _runSpeed = 9f;
  [Export] private float _crouchSpeed = 3f;
  [Export] private float _climbDuration = .2f;

  [Export] private float _jumpVelocity = 8f;
  [Export] private float _gravity = 25f;

  internal float TimeMoving;

  [Export] private float _jumpBufferTime = .1f;
  private float _jumpBufferCounter;

  [Export] private float _slideTime = 1f;
  [Export] private float _slideSpeed = 7f;
  private Vector3 _slideDirection;
  private float _slideTimer;

  internal PetraState LastState;

  internal bool HighClimb;

  internal Vector3[] LastTorsoPos = new Vector3[120];
  internal Vector3[] LastHeadPos = new Vector3[120];

  private CollisionShape3D _collision = null!;
  private float _initCollisionY;
  private float _initCollisionHeight;

  [Export] private bool _adrenaline;
  [Export] private float _adrenalineDeathTime = 5f;
  private float _adrenalineDeathTimer;
  private bool _dying;

  [Export] private float _healStartTime = 1f;
  private float _healTimer;
  [Export] private float _maxSecPerHeal = .5f, _minSecPerHeal = .05f;
  private float _timeHealing, _maxTimeHealing = 1.3f;

  [Export] private float _staminaHealStartTime = 1f;
  private float _staminaTimer;
  [Export] private float _staminaReplenishRate = 35f;

  private Vector2 _mouseRelative;

  internal bool HandsBusyWithHook;
  private bool _justTransitionedToHook;

  public override void _UnhandledInput(InputEvent @event)
  {
    if (@event is InputEventMouseMotion mouseMotion)
      _mouseRelative = mouseMotion.Relative;
  }

  public override void _EnterTree()
  {
    GlobalInstances.Petra = this;
    Health = _maxHealth;
    Stamina = _maxStamina;
  }

  public override void _Ready()
  {
    _collision = GetNode<CollisionShape3D>("CollisionShape3D");
    _initCollisionY = _collision.Position.Y;
    _initCollisionHeight = ((CapsuleShape3D)_collision.Shape).Height;
    _hookCast.Enabled = false;
  }
  
  public override void _PhysicsProcess(double delta)
  {
    if (CurrentState is PetraState.Dead)
      return;
    
    _justTransitionedToHook = false;

    if (Input.IsActionJustPressed("Heal") && !_healAnimPlayer.IsPlaying())
      _healAnimPlayer.Play("Heal");
    
    if (_adrenaline)
    {
      _healTimer = Mathf.Max(_healTimer - (float)delta, 0f);
      _timeHealing = Mathf.Min(_timeHealing + (float)delta, _maxTimeHealing);
      if (Health < _maxHealth && _healTimer == 0f && !_dying)
      {
        _healTimer = Mathf.Lerp(_maxSecPerHeal, _minSecPerHeal, _timeHealing / _maxTimeHealing);
        SetHealth(Mathf.Min(Health + 1, _maxHealth));
      }
    }

    _staminaTimer = Mathf.Max(_staminaTimer - (float)delta, 0f);
    if (Stamina < _maxStamina && _staminaTimer == 0f)
      SetStamina(Mathf.Min(Stamina + _staminaReplenishRate * (float)delta, _maxStamina));

    if (_dying)
    {
      _adrenalineDeathTimer = Mathf.Max(_adrenalineDeathTimer - (float)delta, 0f);
      if (_adrenalineDeathTimer == 0f)
      {
        Die();
        return;
      }
      if (Health > 0)
        _dying = false;
    }
    
    _chestClimbCast.TargetPosition = -_camera.Basis.Z with { Y = 0f };
    _hipsClimbCast.TargetPosition = -_camera.Basis.Z with { Y = 0f };

    if (CurrentState == PetraState.Running)
    {
      _chestClimbCast.TargetPosition *= 1.5f;
      _hipsClimbCast.TargetPosition *= 1.5f;
    }

    float targetColliderHeight, targetColliderY;
    if (CurrentState == PetraState.Crouching)
    {
      if (IsOnFloor())
      {
        targetColliderHeight = 2f * _initCollisionHeight / 3f;
        targetColliderY = 2f * _initCollisionY / 3f;
      }
      else
      {
        targetColliderHeight = 2f * _initCollisionHeight / 3f;
        targetColliderY = 4f * _initCollisionY / 3f;
      }
    }
    else if (CurrentState == PetraState.Sliding)
    {
      targetColliderHeight = 2f * _initCollisionHeight / 3f;
      targetColliderY = 2f * _initCollisionY / 3f;
    }
    else
    {
      targetColliderHeight = _initCollisionHeight;
      targetColliderY = _initCollisionY;
    }
    ((CapsuleShape3D)_collision.Shape).Height = Mathf.Lerp(((CapsuleShape3D)_collision.Shape).Height, targetColliderHeight, 10f * (float)delta);
    _collision.Position = _collision.Position.Lerp(_collision.Position with { Y = targetColliderY }, 10f * (float)delta);

    _chestClimbCast.ForceRaycastUpdate();
    _hipsClimbCast.ForceRaycastUpdate();
    _chestClimbCast.ForceUpdateTransform();
    _hipsClimbCast.ForceUpdateTransform();
    
    UpdateState();

    if (Input.IsActionJustPressed("Hook"))
    {
      if (_swinging)
        ExitHook();
      else
        TryHook();
    }

    if (CurrentState is PetraState.Crouching)
      TorsoMarker = _crouchingTorsoMarker;
    else
      TorsoMarker = _standingTorsoMarker;

    if (CurrentState is PetraState.Sliding)
      HandleSlide((float)delta);
    else
      HandleMovement((float)delta);
    if (_swinging)
      HandleSwing((float)delta);

    MoveAndSlide();

    for (int i = 0; i < LastTorsoPos.Length - 1; i++)
    {
      LastTorsoPos[i] = LastTorsoPos[i + 1];
    }
    LastTorsoPos[^1] = TorsoMarker.GlobalPosition;

    for (int i = 0; i < LastHeadPos.Length - 1; i++)
    {
      LastHeadPos[i] = LastHeadPos[i + 1];
    }
    LastHeadPos[^1] = _camera.GlobalPosition;

    _mouseRelative = Vector2.Zero;
  }

  private void HandleMovement(float deltaF)
  {
    Vector2 curFloorVelocity = new(Velocity.X, -Velocity.Z);
    
    float speed = Mathf.Lerp(curFloorVelocity.Length(), CurrentState switch
    {
      PetraState.Idle => _walkSpeed,
      PetraState.Running => _runSpeed,
      PetraState.Crouching => _crouchSpeed,
      _ => _walkSpeed
    }, 8f * deltaF);

    Vector2 floorVelocity;

    if (IsOnFloor())
    {
      floorVelocity = Input.GetVector(
        negativeX: "Left", positiveX: "Right",
        negativeY: "Down", positiveY: "Up"
      ) * speed;
      floorVelocity = floorVelocity.Rotated(_camera.Rotation.Y);
    }
    else
    {
      floorVelocity = curFloorVelocity.Lerp(Vector2.Zero, .7f * deltaF);
      Vector2 inputOffset = Input.GetVector(
        negativeX: "Left", positiveX: "Right",
        negativeY: "Down", positiveY: "Up"
      ) * .2f;
      inputOffset = inputOffset.Rotated(_camera.Rotation.Y);
      if (inputOffset.Dot(curFloorVelocity) / (inputOffset.Length() * curFloorVelocity.Length()) > Mathf.Sqrt2 / 2f)
        inputOffset *= .1f;
      floorVelocity += inputOffset;
    }

    float yVelocity = Velocity.Y;
    if (!IsOnFloor())
      yVelocity -= _gravity * deltaF;

    if (Input.IsActionJustPressed("Jump"))
      _jumpBufferCounter = _jumpBufferTime;
    else
      _jumpBufferCounter = Mathf.Max(_jumpBufferCounter - deltaF, 0f);

    if (_jumpBufferCounter > 0f && IsOnFloor())
    {
      yVelocity = _jumpVelocity;
      _jumpBufferCounter = 0f;
    }

    Velocity = new Vector3(floorVelocity.X, yVelocity, -floorVelocity.Y);
    
    if (IsOnFloor() && (Velocity.X, Velocity.Z) != (0f, 0f))
      TimeMoving += deltaF;
    else
      TimeMoving = 0f;

    if (CurrentState is PetraState.Running)
    {
      SetStamina(Mathf.Max(Stamina - _staminaSpendRate * deltaF, 0f));
      _staminaTimer = _staminaHealStartTime;
    }
  }

  private void HandleSwing(float deltaF)
  {
    if (!_justTransitionedToHook && Input.IsActionJustPressed("Hook"))
    {
      ExitHook();
      return;
    }
    
    if (Input.IsActionJustPressed("HookAim"))
      HandsBusyWithHook = !HandsBusyWithHook;

    if (!HandsBusyWithHook)
      return;
    
    if (Input.IsActionPressed("RopeIn") && !Input.IsActionPressed("RopeOut"))
      Velocity += (_hookPos - TorsoMarker.GlobalPosition).Normalized() * 40f * deltaF;
    if (Input.IsActionPressed("RopeOut") && !Input.IsActionPressed("RopeIn"))
      Velocity -= (_hookPos - TorsoMarker.GlobalPosition).Normalized() * 40f * deltaF;
    if (Input.IsActionPressed("RopeOut") && Input.IsActionPressed("RopeIn"))
      Velocity -= Velocity.Project(_hookPos - TorsoMarker.GlobalPosition);
  }

  private void HandleSlide(float deltaF)
  {
    if (_slideCast.IsColliding() || !IsOnFloor())
    {
      CurrentState = PetraState.Crouching;
      return;
    }
    
    Vector3 newVelocity = _slideDirection * _slideSpeed;

    if (!IsOnFloor())
      newVelocity.Y = Velocity.Y - _gravity * deltaF;
    
    Velocity = newVelocity;
    
    MoveAndSlide();

    _slideTimer -= deltaF;

    if (_slideTimer <= 0f)
      CurrentState = PetraState.Crouching;
  }

  private void UpdateState()
  {
    switch (CurrentState)
    {
      case PetraState.Idle:
        HandleIdleTransitions();
        break;
      case PetraState.Running:
        HandleRunningTransitions();
        break;
      case PetraState.Crouching:
        HandleCrouchTransitions();
        break;
      case PetraState.Sliding:
        HandleSlideTransitions();
        break;
      default:
        CurrentState = PetraState.Idle;
        break;
    };
  }

  private void HandleIdleTransitions()
  {
    if (Input.IsActionPressed("Run") && Velocity != Vector3.Zero && Stamina > 0f)
      CurrentState = PetraState.Running;
    else if (Input.IsActionJustPressed("Crouch"))
      CurrentState = PetraState.Crouching;
  }


  private void HandleCrouchTransitions()
  {
    if (Input.IsActionPressed("Run") && Velocity != Vector3.Zero && IsOnFloor() && Stamina > 0f)
      CurrentState = PetraState.Running;
    else if (Input.IsActionJustPressed("Crouch"))
      CurrentState = PetraState.Idle;
  }


  private void HandleRunningTransitions()
  {
    if (Input.IsActionJustPressed("Crouch"))
    {
      if (Input.IsActionPressed("Up") && IsOnFloor() && Velocity != Vector3.Zero)
        InitSlide();
      if (Velocity == Vector3.Zero || !IsOnFloor())
        CurrentState = PetraState.Crouching;
    }
    else if (!Input.IsActionPressed("Run") || Velocity == Vector3.Zero || Stamina <= 0f)
      CurrentState = PetraState.Idle;
  }

  private void HandleSlideTransitions()
  {
    if (Input.IsActionPressed("Down"))
      CurrentState = PetraState.Crouching;
    else if (Input.IsActionJustPressed("Jump"))
      CurrentState = PetraState.Idle;
  }

  private void TryHook()
  {
    _hookCast.Enabled = true;
    _hookCast.TargetPosition = Vector3.Forward * 80f;
    _hookCast.ForceShapecastUpdate();
    _hookCast.ForceUpdateTransform();

    if (_hookCast.IsColliding())
    {
      _hookPos = _hookCast.GetCollisionPoint(0);
      _rope.Activate(_hookPos);
      _swinging = true;
      HandsBusyWithHook = true;
      _justTransitionedToHook = true;
    }

    _hookCast.Enabled = false;
  }

  private void ExitHook()
  {
    _swinging = false;
    _rope.Deactivate();
    HandsBusyWithHook = false;
  }

  private void InitSlide()
  {
    _slideDirection = Velocity.Normalized() with { Y = 0f };
    _slideCast.TargetPosition = _slideDirection;
    _slideCast.ForceRaycastUpdate();
    _slideTimer = _slideTime;
    CurrentState = PetraState.Sliding;
  }

  public void TakeDamage(Attack attack)
  {
    SetHealth(Mathf.Max(Health - attack.Damage, 0));
    if (!_dying && !_gruntPlayer.Playing)
      _gruntPlayer.Play();
    // if (Health <= 0)
    // {
    //   if (_adrenaline)
    //   {
    //     if (!_dying)
    //     {
    //       _adrenalineDeathTimer = _adrenalineDeathTime;
    //       _dying = true;
    //       AdrenalineDeath?.Invoke();
    //     }
    //   }
    //   else
    //   {
    //     Die();
    //   }
    // }
    // else
    // {
    //   _healTimer = _healStartTime;
    //   _timeHealing = -_healStartTime;
    // }
    if (!_dying)
    {
      if (!_gruntPlayer.Playing)
        _gruntPlayer.Play();
      
      _healTimer = _healStartTime;
      _timeHealing = -_healStartTime;
    }
    else
    {
      if (_adrenaline)
      {
        _adrenalineDeathTimer = _adrenalineDeathTime;
        AdrenalineDeath?.Invoke();
      }
      else
      {
        Die();
      }
    }
  }

  private void SetHealth(int health)
  {    
    Health = health;
    if (health <= 0)
    {
      _dying = true;
    }
    else
    {
      _dying = false;
    }
    HealthChanged?.Invoke(Health);
  }
  private void SetStamina(float stamina)
  {
    Stamina = stamina;
    StaminaChanged?.Invoke(Stamina);
  }

  private void Die()
  {
    Died?.Invoke();

    _deathRaycast.ForceRaycastUpdate();
    _deathRaycast.ForceUpdateTransform();
    if (_deathRaycast.IsColliding())
      GlobalPosition = _deathRaycast.GetCollisionPoint();

    CurrentState = PetraState.Dead;
    _camera.Die();
  }

  private void Heal(int health)
  {
    if (Health + health <= _maxHealth)
      SetHealth(Health + health);
  }
}
