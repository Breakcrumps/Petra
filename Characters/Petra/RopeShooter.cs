using Godot;
using Godot.Collections;
using Petra.Static;
using VerletRope4.Physics;

internal sealed partial class RopeShooter : Marker3D
{
    [Export] private Camera3D _camera = null!;
    [Export] private Marker3D _target = null!;
    [Export] private VerletRopeSimulated _rope = null!;
    [Export] private float _maxRange = 30f;

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("Hook"))
            FireRope();
        else if (@event.IsActionReleased("Hook"))
            DetachRope();
    }

    public override void _PhysicsProcess(double delta)
        => _rope.RopeLength = _target.GlobalPosition.DistanceTo(GlobalPosition);

    private void FireRope()
    {
        PhysicsDirectSpaceState3D spaceState = GetWorld3D().DirectSpaceState;
        Vector3 origin = _camera.GlobalPosition;
        Vector3 end = origin - _camera.GlobalTransform.Basis.Z * _maxRange;

        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(origin, end);
        query.Exclude = [GlobalInstances.Petra.GetRid()];

        Dictionary result = spaceState.IntersectRay(query);
        if (result.Count == 0)
            return;

        if (result["collider"].AsGodotObject() is not Node3D hitCollider)
            return;

        Vector3 hitPos = result["position"].AsVector3();
        Vector3 hitNormal = result["normal"].AsVector3();

        _target.Reparent(hitCollider, keepGlobalTransform: false);
        _target.GlobalPosition = hitPos + hitNormal * .05f;

        float dist = GlobalPosition.DistanceTo(hitPos);
        _rope.RopeLength = dist;
        _rope.ResetRopeButton.Call();
        _rope.Visible = true;
    }

    private void DetachRope()
    {
        _rope.Visible = false;

        if (_target.GetParent() != this)
            _target.Reparent(this, keepGlobalTransform: false);

        _target.Position = Vector3.Zero;
    }
}
