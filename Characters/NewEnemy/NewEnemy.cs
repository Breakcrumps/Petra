using System;
using Godot;
using Petra.Guns.Scripts;
using Petra.Static;
using Petra.Types;

namespace Petra.Characters.NewEnemy;

internal sealed partial class NewEnemy : CharacterBody3D, IDamageable
{
  private enum LookAtMode { HeadOnly, HeadAndBody, Aim }
  private LookAtMode _lookAtMode;
  
  [Export] private int _maxHealth = 100;
  internal int Health;
  [Export] private float _reactionTime = .2f;
  
  [Export] private CollisionShape3D _collision = null!;
  [Export] private AnimationPlayer _animPlayer = null!;
  [Export] private LookAtModifier3D _torsoLA = null!;
  [Export] private LookAtModifier3D _neckLA = null!;
  [Export] private EnemyFlinchModifier _flinchMod = null!;
  [Export] private Marker3D _neckTarget = null!;
  [Export] private Marker3D _torsoTarget = null!;
  [Export] private Skeleton3D _skeleton = null!;
  [Export] private EnemyGunNode _gun = null!;
  [Export] private AlertArea _alertArea = null!;
  [Export] private EnemyBoneSim _ragdoll = null!;

  private float _shootTimer;

  private bool _dead;

  public override void _Ready()
  {
    _animPlayer.Play("Idle");
    _torsoLA.Active = false;
    _torsoLA.Influence = 0f;
    _neckLA.Active = true;
    _neckLA.Influence = 0f;
    _gun.ReactionTime = _reactionTime;
    Health = _maxHealth;

    GlobalInstances.Petra.Died += StopBattle;

    _timeToLive = GD.Randf() * 3f + 5f;
  }

  public override void _ExitTree()
    => GlobalInstances.Petra.Died -= StopBattle;

  private float _timeAlive;
  private float _timeToLive;

  public override void _PhysicsProcess(double delta)
  {
    if (_dead)
      return;
    
    switch (_lookAtMode)
    {
      case LookAtMode.HeadOnly:
        Attention((float)delta);
        break;
      case LookAtMode.HeadAndBody:
        FullAttention();
        break;
      case LookAtMode.Aim:
        Aim((float)delta);
        break;
    }
  }

  private void Aim(float deltaF)
  {
    Vector3 targetTorso;
    if (GlobalPosition.DistanceSquaredTo(GlobalInstances.Petra.GlobalPosition) < 1f)
      targetTorso = GlobalInstances.Petra.TorsoMarker.GlobalPosition;
    else
      targetTorso = GlobalInstances.Petra.HeadPoint.GlobalPosition;
    _torsoTarget.GlobalPosition = _torsoTarget.GlobalPosition.Lerp(targetTorso, 10f * deltaF);
    _neckTarget.GlobalPosition = GlobalInstances.Petra.HeadPoint.GlobalPosition;
    _shootTimer = Mathf.Max(_shootTimer - deltaF, 0f);

    if (
      _animPlayer.CurrentAnimation != "Shoot" && _animPlayer.CurrentAnimation != "Draw"
      && _gun.CartridgesChambered != 0 && _torsoLA.Influence >= .95f && _shootTimer == 0f
    )
    {
      _animPlayer.Play("Shoot");
      _shootTimer = (float)_animPlayer.GetAnimation("Shoot").Length + GD.Randf() * .2f;
    }
    if (_gun.CartridgesChambered == 0)
    {
      _animPlayer.Play("Reload");
    }

    if (_animPlayer.CurrentAnimation == "Reload" || _animPlayer.CurrentAnimation == "Draw")
    {
      _neckLA.Influence = Mathf.Lerp(_neckLA.Influence, 0f, 10f * deltaF);
      _torsoLA.Influence = Mathf.Lerp(_torsoLA.Influence, 0f, 10f * deltaF);
    }
    else
    {
      _neckLA.Influence = Mathf.Lerp(_neckLA.Influence, 1f, 10f * deltaF);
      _torsoLA.Influence = Mathf.Lerp(_torsoLA.Influence, 1f, 10f * deltaF);
    }
  }

  private void FullAttention()
  {
    Transform3D spineBoneTransform = _skeleton.GetBoneGlobalPose(_skeleton.FindBone(_torsoLA.BoneName));
    Vector3 bonePos = (_skeleton.GlobalTransform * spineBoneTransform).Origin;
    Vector3 difVector = GlobalInstances.Petra.GlobalPosition - GlobalPosition;
    float angle = (-GlobalBasis.Z).SignedAngleTo(difVector, Vector3.Up);
    _torsoTarget.GlobalPosition = bonePos + new Vector3(0f, 0f, -1f).Rotated(Vector3.Up, Mathf.Min(2 * Mathf.Sign(angle) * Mathf.Clamp(Math.Abs(angle) - Mathf.Pi / 2f, 0, Mathf.Pi), 3f * Mathf.Pi / 4f));
    _neckTarget.GlobalPosition = GlobalInstances.Petra.HeadPoint.GlobalPosition;
  }

  private void Attention(float deltaF)
  {
    Vector3 difVector = GlobalInstances.Petra.GlobalPosition - GlobalPosition;
    if (difVector.Dot(-GlobalBasis.Z) < 0f || difVector.LengthSquared() > 25f)
    {
      _neckLA.Influence = Mathf.Lerp(_neckLA.Influence, 0f, 5f * deltaF);
      return;
    }
    _neckLA.Influence = Mathf.Lerp(_neckLA.Influence, 1f, 5f * deltaF);
    _neckTarget.GlobalPosition = GlobalInstances.Petra.HeadPoint.GlobalPosition;
  }

  public void TakeDamage(Attack attack)
  {
    if (_dead)
      return;
    Health -= attack.Damage;
    _alertArea.Alert();
    if (Health <= 0f)
    {
      Die(attack);
      return;
    }
    _flinchMod.TriggerFlinch(attack);
    if (_lookAtMode is not LookAtMode.Aim)
      InitBattle();
  }

  internal async void Alert()
  {
    if (_dead || _lookAtMode is LookAtMode.Aim)
      return;
    await ToSignal(GetTree().CreateTimer(_reactionTime), SceneTreeTimer.SignalName.Timeout);
    InitBattle();
  }

  private void InitBattle()
  {
    _animPlayer.Play("Draw");
    _gun.AnimPlayer.Play("Cock");
    _lookAtMode = LookAtMode.Aim;
    _torsoLA.Active = true;
  }

  private void StopBattle()
  {
    _animPlayer.Play("Idle");
    _torsoLA.Active = false;
    _lookAtMode = LookAtMode.HeadOnly;
  }

  private void Die(Attack attack)
  {
    _dead = true;
    _collision.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
    _ragdoll.StartRagdoll(attack);
  }

  public int GetHealth()
    => Health;
}
