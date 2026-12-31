using Godot;
using Petra.Guns.Scripts;
using Petra.Types;

namespace Petra.Characters.NewEnemy;

internal sealed partial class EnemyBoneSim : PhysicalBoneSimulator3D
{
    [Export] private float _kneeBendDegrees = -10f;
    [Export] private EnemyGunNode _enemyGunNode = null!;

    private Skeleton3D _skeletonParent = null!;
    private PhysicalBone3D _upperSpineBone = null!;
    private PhysicalBone3D _lowerSpineBone = null!;

    public override void _Ready()
    {
        _skeletonParent = GetParent<Skeleton3D>();

        foreach (Node child in GetChildren())
        {
            if (child is not PhysicalBone3D physBone)
                continue;

            physBone.CollisionLayer = 0;
            physBone.CollisionMask = 21;
            physBone.JointType = PhysicalBone3D.JointTypeEnum.Type6Dof;

            if (physBone.GetNodeOrNull<Area3D>("Area3D") is Hurtbox hurtboxArea)
            {
                hurtboxArea.CollisionLayer = 128;
                hurtboxArea.CollisionMask = 0;
                _enemyGunNode.BulletSpawner.ExcludeNodes.Add(hurtboxArea);
            }
            if (physBone.GetNodeOrNull<Hurtbox>("EnemyHurtbox") is Hurtbox hurtboxArea2)
            {
                hurtboxArea2.CollisionLayer = 128;
                hurtboxArea2.CollisionMask = 0;
                _enemyGunNode.BulletSpawner.ExcludeNodes.Add(hurtboxArea2);
            }
            if (physBone.GetNodeOrNull<Hurtbox>("Hurtbox") is Hurtbox hurtboxArea3)
            {
                hurtboxArea3.CollisionLayer = 128;
                hurtboxArea3.CollisionMask = 0;
                _enemyGunNode.BulletSpawner.ExcludeNodes.Add(hurtboxArea3);
            }

            string name = child.Name.ToString();
            if (name.Contains("Leg") && !name.Contains("Up"))
            {
                physBone.Set("joint_constraints/x/angular_limit_upper", 110f);
                physBone.Set("joint_constraints/x/angular_limit_lower", 0f);
            }
            else if (name.Contains("Neck"))
            {
                physBone.Set("joint_constraints/x/angular_limit_upper", 6.5f);
                physBone.Set("joint_constraints/x/angular_limit_lower", -6.5f);
                physBone.Set("joint_constraints/z/angular_limit_upper", 6.5f);
                physBone.Set("joint_constraints/z/angular_limit_lower", -6.5f);
                // It seems that Y is the looking around axis.
            }
            else if (name.Contains("ForeArm"))
            {
                physBone.Set("joint_constraints/x/angular_limit_upper", 0f);
                physBone.Set("joint_constraints/x/angular_limit_lower", -45f);
            }
            else if (name.Contains("Arm"))
            {
                physBone.Set("joint_constraints/x/angular_limit_upper", 45f);
                physBone.Set("joint_constraints/x/angular_limit_lower", -45f);
            }
            else if (name.Contains("Spine"))
            {
                physBone.Set("joint_constraints/x/angular_limit_upper", 2.5f);
                physBone.Set("joint_constraints/x/angular_limit_lower", -10f);
                physBone.Set("joint_constraints/z/angular_limit_upper", 5f);
                physBone.Set("joint_constraints/z/angular_limit_lower", -5f);
                if (name.Contains("Spine2"))
                    _upperSpineBone = physBone;
                else
                    _lowerSpineBone = physBone;
            }
            else
            {
                physBone.Set("joint_constraints/x/angular_limit_upper", 5f);
                physBone.Set("joint_constraints/x/angular_limit_lower", -5f);
            }
        }

        _enemyGunNode.BulletSpawner.GenerateExcludeRids();
    }

    internal void StartRagdoll(Attack attack)
    {      
        foreach (Node child in GetChildren())
        {
            if (child is not PhysicalBone3D physBone)
                continue;

            physBone.CollisionLayer = 64;
            if (physBone.GetNodeOrNull<Area3D>("Area3D") is Area3D hurtboxArea)
                hurtboxArea.CollisionLayer = 0;
            if (physBone.GetNodeOrNull<Hurtbox>("EnemyHurtbox") is Area3D hurtboxArea2)
                hurtboxArea2.CollisionLayer = 0;
        }
          
        PhysicalBonesStartSimulation();
        PhysicalBone3D? closestBone = GetClosestBone(attack.Position);
        if (closestBone is not null)
        {
            Vector3 localHitOffset = attack.Position - closestBone.GlobalPosition;
            closestBone.ApplyImpulse(attack.Impulse, localHitOffset);
        }
        _upperSpineBone.ApplyImpulse(
            _skeletonParent.GlobalBasis.Y * (GD.Randf() * 10f + 2f)
            + _skeletonParent.GlobalBasis.Z * (GD.Randf() * .1f),
            Vector3.Up * .1f
        );
        _lowerSpineBone.ApplyImpulse(_skeletonParent.GlobalBasis.Y * (GD.Randf() * 7f + 1f), Vector3.Up * .1f);
        // if (GD.Randf() > .5f)
        //     BendKnees();
        Influence = 0f;
        CreateTween().TweenProperty(this, SkeletonModifier3D.PropertyName.Influence.ToString(), 1f, .5);
    }

    private PhysicalBone3D? GetClosestBone(Vector3 hitPosition)
    {
        PhysicalBone3D? closest = null;
        float minDistSq = float.MaxValue;

        foreach (Node node in GetChildren())
        {
            if (node is not PhysicalBone3D physBone)
                continue;
            
            float distSq = physBone.GlobalPosition.DistanceSquaredTo(hitPosition);
            if (distSq < minDistSq)
            {
                minDistSq = distSq;
                closest = physBone;
            }
        }

        return closest;
    }

    private void BendKnees()
    {
        Quaternion kneeBend = Quaternion.FromEuler(new Vector3(Mathf.DegToRad(_kneeBendDegrees), 0f, 0f));

        for (int i = 0; i < _skeletonParent.GetBoneCount(); i++)
        {
            string boneName = _skeletonParent.GetBoneName(i);
            if (boneName.Contains("Leg") && !boneName.Contains("Up"))
                _skeletonParent.SetBonePoseRotation(i, _skeletonParent.GetBonePoseRotation(i) * kneeBend);
        }
    }
}
