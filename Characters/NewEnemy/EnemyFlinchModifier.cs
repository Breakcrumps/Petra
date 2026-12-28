using Godot;
using Petra.Types;

namespace Petra.Characters.NewEnemy;

[GlobalClass]
internal sealed partial class EnemyFlinchModifier : SkeletonModifier3D
{
    [Export] private float _maxKickDegrees = 18f;
    [Export] private float _kickInDuration = .05f;
    [Export] private float _kickOutDuration = .22f;
    [Export] private float _maxFlinchRadius = .6f;
    [Export] private float _minFlinchInfluence = .25f;

    private int _flinchBoneIdx = -1;
    private Vector3 _worldKickAxis = Vector3.Right;
    private Tween? _tween;

    private EnemySkeleton _skeletonParent = null!;

    public override void _Ready()
    {
        _skeletonParent = GetParent<EnemySkeleton>();
        Influence = 0f;
    }

    public void TriggerFlinch(Attack attack)
    {
        (int boneId, float distSq) = _skeletonParent.GetClosestFlinchBone(attack.Position);
        if (boneId < 0)
            return;

        _flinchBoneIdx = boneId;

        float dist = Mathf.Sqrt(distSq);
        float t = Mathf.Clamp(1f - (dist / _maxFlinchRadius), 0f, 1f);
        float falloff = t * t * (3f - 2f * t);
        float peakInfluence = Mathf.Lerp(_minFlinchInfluence, 1f, falloff);

        Vector3 hitDir = attack.Impulse.Normalized();
        Vector3 worldAxis = Vector3.Up.Cross(hitDir);
        if (worldAxis.LengthSquared() < 0.001f)
            worldAxis = Vector3.Right;
        _worldKickAxis = worldAxis.Normalized();

        _tween?.Kill();
        _tween = CreateTween();
        _tween.TweenProperty(this, SkeletonModifier3D.PropertyName.Influence.ToString(), peakInfluence, _kickInDuration)
            .SetEase(Tween.EaseType.Out);
        _tween.TweenProperty(this, SkeletonModifier3D.PropertyName.Influence.ToString(), 0f, _kickOutDuration)
            .SetEase(Tween.EaseType.InOut);
    }

    public override void _ProcessModificationWithDelta(double _)
    {
        if (_flinchBoneIdx < 0 || Influence <= .001f)
            return;

        Basis boneGlobalBasis = (_skeletonParent.GlobalTransform * _skeletonParent.GetBoneGlobalPose(_flinchBoneIdx)).Basis;
        Vector3 localAxis = (boneGlobalBasis.Inverse() * _worldKickAxis).Normalized();
        Quaternion localKick = new(localAxis, Mathf.DegToRad(_maxKickDegrees));

        Quaternion currentRot = _skeletonParent.GetBonePoseRotation(_flinchBoneIdx);
        _skeletonParent.SetBonePoseRotation(_flinchBoneIdx, currentRot * localKick);
    }
}
