using Godot;
using Godot.Collections;
using Petra.Characters;
using Petra.Types;
using Petra.Utils.BulletReactors;

namespace Petra.Objects.Guns.Bullet;

[GlobalClass]
internal sealed partial class Bullet : Node3D
{
  [Export] private MeshInstance3D _mesh1 = null!;
  [Export] private MeshInstance3D _mesh2 = null!;
  [Export] private PackedScene _decalScene = null!;
  [Export] private float _secsToLive = 3f;
  private float _secsLived;

  internal int Damage;
  internal float Speed;

  private float _mass = .0095f;

  public override void _Ready()
    => _mesh1.Layers = _mesh2.Layers = 0;

  public override void _PhysicsProcess(double delta)
  {
    Vector3 nextPos = GlobalPosition - Basis.Z * Speed * (float)delta;
    CheckCollisions(GlobalPosition, nextPos);
    GlobalPosition = nextPos;

    if (_secsLived != 0f)
      _mesh1.Layers = _mesh2.Layers = 1;
    
    _secsLived += (float)delta;

    if (_secsLived >= _secsToLive)
      QueueFree();
  }

  internal void CheckCollisions(Vector3 from, Vector3 to, PhysicsBody3D? excludedBody = null, bool hitBackFaces = false)
  {
    PhysicsDirectSpaceState3D spaceState = GetWorld3D().DirectSpaceState;
    Array<Rid> exclude = [];

    if (excludedBody is not null)
      exclude.Add(excludedBody.GetRid());

    while (Damage > 0)
    {
      PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(from, to);
      query.Exclude = exclude;
      query.HitBackFaces = hitBackFaces;
      query.CollisionMask = uint.MaxValue;
      Dictionary result = spaceState.IntersectRay(query);

      if (result.Count == 0)
        break;

      Vector3 hitPos = result["position"].AsVector3();
      Vector3 normal = result["normal"].AsVector3();
      Node collider = (Node)(GodotObject)result["collider"];
      Rid hitRid = result["rid"].AsRid();

      Vector3 impulse = -Speed * _mass * GlobalBasis.Z;

      if (collider is IBreakable breakable)
        _ = breakable.GetBreaker().Break(hitPos, impulse);
      else if (collider is not CharacterBody3D)
        SpawnDecal(hitPos, _decalScene, normal, collider);

      if (collider is IDamageable damageable)
        damageable.TakeDamage(new Attack(Attack.AttackType.Bullet, Damage, impulse, hitPos));

      if (collider is RigidBody3D rigidBody)
      {
        Vector3 hitPoint = hitPos - rigidBody.GlobalPosition;
        float distToHitPoint = hitPoint.Length();
        float impulseMult = -7f * distToHitPoint * distToHitPoint + 1f;
        rigidBody.ApplyImpulse(impulseMult * impulse, hitPoint);
      }

      if (collider is PhysicalBone3D physBone)
      {
        Vector3 hitPoint = hitPos - physBone.GlobalPosition;
        physBone.ApplyImpulse(impulse, hitPoint);
      }

      if (collider is IPenetrable penetrable)
      {
        Speed *= penetrable.GetImpulseFromBulletCoefficient();
        Damage -= penetrable.GetDamageReduction();

        if (Damage <= 0 || Speed <= .1f)
        {
          QueueFree();
          return;
        }

        Array<Rid> exitExclude = [];
  
        while (true)
        {
          PhysicsRayQueryParameters3D exitQuery = PhysicsRayQueryParameters3D.Create(to, hitPos);
          exitQuery.Exclude = exitExclude;
          Dictionary exitResult = spaceState.IntersectRay(exitQuery);

          if (exitResult.Count == 0) 
            break;

          Node hitCollider = (Node)(GodotObject)exitResult["collider"];

          if (hitCollider == collider)
          {
            Vector3 exitPosition = exitResult["position"].AsVector3();
            Vector3 exitNormal = exitResult["normal"].AsVector3();
            SpawnDecal(exitPosition, _decalScene, exitNormal, collider);
            break;
          }
          
          exitExclude.Add(exitResult["rid"].AsRid());
        }

        exclude.Add(hitRid);
        from = hitPos - Basis.Z * .01f;
      }
      
      if (collider is PhysicsBody3D physicsBody && physicsBody.CollisionLayer == 16)
        continue;

      if (collider is not (IPenetrable or IBreakable))
      {
        QueueFree();
        return;
      }
    }
  }

  private static void SpawnDecal(Vector3 hitPosition, PackedScene decalScene, Vector3 normal, Node collider)
  {
    Decal bulletHole = decalScene.Instantiate<Decal>();
    collider.AddChild(bulletHole);

    bulletHole.CullMask = collider is VisualInstance3D visual ? visual.Layers : 4;
    
    bulletHole.GlobalPosition = hitPosition;
    Vector3 upVector = Mathf.Abs(normal.Dot(Vector3.Up)) > .99f 
      ? Vector3.Forward 
      : Vector3.Up;
    bulletHole.LookAt(hitPosition + normal, upVector);
    bulletHole.RotateObjectLocal(Vector3.Right, -Mathf.Pi / 2f);
  }
}
