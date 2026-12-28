using System.Collections.Generic;
using Godot;

namespace Petra.Characters.NewEnemy;

internal sealed partial class EnemySkeleton : Skeleton3D
{
    private readonly List<int> _flinchBoneIds = [];
    
    public override void _Ready()
    {
        int boneCount = GetBoneCount();
        for (int boneIdx = 0; boneIdx < boneCount; boneIdx++)
        {
            if (
                GetBoneName(boneIdx).ToString().Contains("Neck")
                || GetBoneName(boneIdx).ToString().Contains("Spine")
            )
                _flinchBoneIds.Add(boneIdx);
        }
    }
    
    internal (int id, float distSq) GetClosestFlinchBone(Vector3 hitPosition)
    {
        int closestId = -1;
        float minDistSq = float.MaxValue;

        foreach (int boneId in _flinchBoneIds)
        {
            Vector3 boneWorldPos = (GlobalTransform * GetBoneGlobalPose(boneId)).Origin;
            float distSq = boneWorldPos.DistanceSquaredTo(hitPosition);
            if (distSq < minDistSq)
            {
                minDistSq = distSq;
                closestId = boneId;
            }
        }

        return (closestId, minDistSq);
    }
}