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
  private int _health;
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
    _health = _maxHealth;

    GlobalInstances.Petra.Died += StopBattle;
  }

  public override void _ExitTree()
    => GlobalInstances.Petra.Died -= StopBattle;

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
    _torsoTarget.GlobalPosition = GlobalInstances.Petra.HeadPoint.GlobalPosition;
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
    _health -= attack.Damage;
    if (_health <= 0f)
    {
      Die(attack);
      _dead = true;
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
    _alertArea.Alert();
  }

  private void StopBattle()
  {
    _animPlayer.Play("Idle");
    _torsoLA.Active = false;
    _lookAtMode = LookAtMode.HeadOnly;
  }

  private void Die(Attack attack)
  {
    _collision.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
    _ragdoll.StartRagdoll(attack);
  }
}
