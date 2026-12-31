using Godot;
using Godot.Collections;
using Petra.Static;

internal sealed partial class AnotherRope : Marker3D
{
    [Export] private Camera3D _camera = null!;
    [Export] private float _maxRange = 30f;

    [ExportGroup("Rope Shape")]
    [Export(PropertyHint.Range, "4,120,1")] private int _segmentCount = 32;
    [Export] private float _ropeRadius = .04f;
    [Export(PropertyHint.Range, "3,16,1")] private int _radialSides = 6;
    [Export] private Material? _ropeMaterial;

    [ExportGroup("Physics & Collision")]
    [Export] private float _gravity = 19.6f;
    [Export(PropertyHint.Range, ".90,1.0,.001")] private float _damping = .99f;
    [Export(PropertyHint.Range, "1,20,1")] private int _constraintIterations = 8;
    [Export(PropertyHint.Layers3DPhysics)] private uint _collisionMask = 1;
    [Export] private float _slideFriction = .85f;

    private Vector3[] _pos = [];
    private Vector3[] _prevPos = [];
    private ImmediateMesh _mesh = null!;
    private MeshInstance3D _meshInstance = null!;
    private PhysicsRayQueryParameters3D _rayQuery = new();
    private float _ropeLength;
    private Node3D? _attachedBody;
    private Vector3 _localAnchor;
    private bool _isHooked;

    public override void _Ready()
    {
        _mesh = new ImmediateMesh();
        _meshInstance = new MeshInstance3D
        {
            Mesh = _mesh,
            MaterialOverride = _ropeMaterial,
            TopLevel = true
        };
        AddChild(_meshInstance);

        _rayQuery.Exclude = [GlobalInstances.Petra.GetRid()];

        DetachRope();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("Hook"))
            FireRope();
        else if (@event.IsActionReleased("Hook"))
            DetachRope();
    }

    private void FireRope()
    {
        PhysicsDirectSpaceState3D spaceState = GetWorld3D().DirectSpaceState;
        Vector3 origin = GlobalPosition;
        Vector3 end = origin - _camera.GlobalTransform.Basis.Z * _maxRange;

        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(origin, end, _collisionMask);
        query.Exclude = [GlobalInstances.Petra.GetRid()];

        Dictionary result = spaceState.IntersectRay(query);
        if (result.Count == 0)
            return;

        if (result["collider"].AsGodotObject() is not Node3D hitCollider)
            return;

        Vector3 hitPos = result["position"].AsVector3();
        Vector3 hitNormal = result["normal"].AsVector3();
        Vector3 worldAnchor = hitPos + hitNormal * _ropeRadius;

        _attachedBody = hitCollider;
        _localAnchor = hitCollider.ToLocal(worldAnchor);
        _ropeLength = GlobalPosition.DistanceTo(worldAnchor);
        _isHooked = true;

        _segmentCount = (int)(GlobalPosition.DistanceTo(hitPos) * 10f);
        ResetRope(worldAnchor);
        _meshInstance.Visible = true;
    }

    private void DetachRope()
    {
        _isHooked = false;
        _attachedBody = null;
        _meshInstance.Visible = false;
        _mesh.ClearSurfaces();
    }

    private Vector3 GetWorldAnchor()
        => IsInstanceValid(_attachedBody) ? _attachedBody.ToGlobal(_localAnchor) : GlobalPosition;

    private void ResetRope(Vector3 endPos)
    {
        int count = Mathf.Max(2, _segmentCount + 1);
        _pos = new Vector3[count];
        _prevPos = new Vector3[count];

        Vector3 start = GlobalPosition;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)(count - 1);
            Vector3 p = start.Lerp(endPos, t);
            _pos[i] = p;
            _prevPos[i] = p;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_isHooked)
            return;

        if (!IsInstanceValid(_attachedBody))
        {
            DetachRope();
            return;
        }

        if (_pos.Length < 2)
            return;

        float dt = (float)delta;
        SimulatePoints(dt);
        SolveConstraintsAndCollisions();
    }

    public override void _Process(double delta)
    {
        if (_isHooked && _pos.Length >= 2)
            RebuildTubeMesh();
    }

    private void SimulatePoints(float dt)
    {
        Vector3 accel = Vector3.Down * _gravity * (dt * dt);

        for (int i = 1; i < _pos.Length - 1; i++)
        {
            Vector3 velocity = (_pos[i] - _prevPos[i]) * _damping;
            _prevPos[i] = _pos[i];
            _pos[i] += velocity + accel;
        }
    }

    private void SolveConstraintsAndCollisions()
    {
        float segmentLength = _ropeLength / (_pos.Length - 1);
        PhysicsDirectSpaceState3D spaceState = GetWorld3D().DirectSpaceState;
        _rayQuery.CollisionMask = _collisionMask;
        Vector3 endAnchor = GetWorldAnchor();

        for (int iter = 0; iter < _constraintIterations; iter++)
        {
            _pos[0] = GlobalPosition;
            _pos[^1] = endAnchor;

            for (int i = 0; i < _pos.Length - 1; i++)
            {
                Vector3 delta = _pos[i + 1] - _pos[i];
                float dist = delta.Length();
                if (dist < .0001f)
                    continue;

                float diff = (dist - segmentLength) / dist;
                Vector3 correction = delta * diff;

                bool lockA = i == 0;
                bool lockB = (i + 1) == _pos.Length - 1;

                if (!lockA && !lockB)
                {
                    _pos[i] += correction * .5f;
                    _pos[i + 1] -= correction * .5f;
                }
                else if (!lockA)
                {
                    _pos[i] += correction;
                }
                else if (!lockB)
                {
                    _pos[i + 1] -= correction;
                }
            }

            if (iter == _constraintIterations - 1)
                ResolveCollisions(spaceState);
        }
    }

    private void ResolveCollisions(PhysicsDirectSpaceState3D spaceState)
    {
        for (int i = 1; i < _pos.Length - 1; i++)
        {
            Vector3 from = _prevPos[i];
            Vector3 to = _pos[i];
            if (from.DistanceSquaredTo(to) < .000001f)
                continue;

            _rayQuery.From = from;
            _rayQuery.To = to;

            Dictionary hit = spaceState.IntersectRay(_rayQuery);
            if (hit.Count == 0)
                continue;

            Vector3 hitPos = hit["position"].AsVector3();
            Vector3 normal = hit["normal"].AsVector3();

            Vector3 resolved = hitPos + normal * _ropeRadius;

            Vector3 vel = _pos[i] - _prevPos[i];
            Vector3 tangentVel = vel - normal * vel.Dot(normal);

            _pos[i] = resolved;
            _prevPos[i] = resolved - tangentVel * _slideFriction;
        }
    }

    private void RebuildTubeMesh()
    {
        _mesh.ClearSurfaces();
        _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);

        Vector3[][] rings = new Vector3[_pos.Length][];

        for (int i = 0; i < _pos.Length; i++)
        {
            Vector3 forward = i == 0
                ? (_pos[1] - _pos[0]).Normalized()
                : i == _pos.Length - 1
                    ? (_pos[i] - _pos[i - 1]).Normalized()
                    : (_pos[i + 1] - _pos[i - 1]).Normalized();

            if (forward.LengthSquared() < .001f)
                forward = Vector3.Up;

            Vector3 refUp = Mathf.Abs(forward.Dot(Vector3.Up)) > .95f ? Vector3.Right : Vector3.Up;
            Vector3 right = forward.Cross(refUp).Normalized();
            Vector3 up = right.Cross(forward).Normalized();

            rings[i] = new Vector3[_radialSides];
            for (int s = 0; s < _radialSides; s++)
            {
                float angle = Mathf.Tau * s / _radialSides;
                Vector3 offset = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * _ropeRadius;
                rings[i][s] = _pos[i] + offset;
            }
        }

        float uvTileV = _ropeLength / Mathf.Max(0.01f, _ropeRadius * Mathf.Tau);

        for (int i = 0; i < _pos.Length - 1; i++)
        {
            float v0 = i / (float)(_pos.Length - 1) * uvTileV;
            float v1 = (i + 1) / (float)(_pos.Length - 1) * uvTileV;

            for (int s = 0; s < _radialSides; s++)
            {
                int nextS = (s + 1) % _radialSides;
                float u0 = s / (float)_radialSides;
                float u1 = (s + 1) / (float)_radialSides;

                Vector3 a = rings[i][s];
                Vector3 b = rings[i][nextS];
                Vector3 c = rings[i + 1][nextS];
                Vector3 d = rings[i + 1][s];

                Vector3 tangentDir = (d - a).Normalized();
                Plane tangent = new(tangentDir, 1f);

                Vector3 n1 = (b - a).Cross(c - a).Normalized();
                _mesh.SurfaceSetNormal(n1);
                _mesh.SurfaceSetTangent(tangent);
                _mesh.SurfaceSetUV(new Vector2(u0, v0));
                _mesh.SurfaceAddVertex(a);
                _mesh.SurfaceSetUV(new Vector2(u1, v0));
                _mesh.SurfaceAddVertex(b);
                _mesh.SurfaceSetUV(new Vector2(u1, v1));
                _mesh.SurfaceAddVertex(c);

                Vector3 n2 = (c - a).Cross(d - a).Normalized();
                _mesh.SurfaceSetNormal(n2);
                _mesh.SurfaceSetTangent(tangent);
                _mesh.SurfaceSetUV(new Vector2(u0, v0));
                _mesh.SurfaceAddVertex(a);
                _mesh.SurfaceSetUV(new Vector2(u1, v1));
                _mesh.SurfaceAddVertex(c);
                _mesh.SurfaceSetUV(new Vector2(u0, v1));
                _mesh.SurfaceAddVertex(d);
            }
        }

        _mesh.SurfaceEnd();
    }
}
