using Godot;

namespace Petra.Characters;

internal sealed partial class NpcRagSim : PhysicalBoneSimulator3D
{
  public override void _Ready()
  {
    foreach (Node node in GetChildren())
    {
      if (node is not PhysicalBone3D physBone)
        continue;

      physBone.CollisionLayer = 2;
      physBone.CollisionMask = 31;
      physBone.JointType = PhysicalBone3D.JointTypeEnum.Type6Dof;
    }
  }
}
