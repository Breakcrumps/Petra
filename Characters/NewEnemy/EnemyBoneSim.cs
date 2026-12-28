using Godot;
using Petra.Types;

namespace Petra.Characters.NewEnemy;

internal sealed partial class EnemyBoneSim : PhysicalBoneSimulator3D
{
    [Export] private float _kneeBendDegrees = -1.5f;
    private Skeleton3D _skeletonParent = null!;

    public override void _Ready()
        => _skeletonParent = GetParent<Skeleton3D>();

    public override void _EnterTree()
    {
        foreach (Node child in GetChildren())
        {
            if (child is not PhysicalBone3D physBone)
                continue;

            physBone.CollisionLayer = 64;
            physBone.CollisionMask = 21;
            physBone.JointType = PhysicalBone3D.JointTypeEnum.Type6Dof;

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
            }
            else
            {
                physBone.Set("joint_constraints/x/angular_limit_upper", 5f);
                physBone.Set("joint_constraints/x/angular_limit_lower", -5f);
            }
        }
    }

    internal void StartRagdoll(Attack attack)
    {        
        PhysicalBonesStartSimulation();
        PhysicalBone3D? closestBone = GetClosestBone(attack.Position);
        if (closestBone is not null)
        {
            Vector3 localHitOffset = attack.Position - closestBone.GlobalPosition;
            closestBone.ApplyImpulse(attack.Impulse, localHitOffset);
        }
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
}
