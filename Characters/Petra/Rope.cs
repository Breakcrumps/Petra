using Godot;
using Godot.Collections;
using Petra.Static;

namespace Petra.Characters.Petra;

[GlobalClass]
internal sealed partial class Rope : Node3D
{
    [Export] internal float ReelSpeed = 4f;
    [Export] private float _minLength = .5f;
    [Export] private float _maxLength = 40f;
    [Export] private float _ropeRadius = .04f;
    [Export] private int _radialSegments = 6;

    internal float TotalLen() => _segmentLength * Mathf.Max(1, _pos.Length - 1);
    internal Vector3 PullAnchor() => _pos.Length > 1 ? _pos[1] : _targetPos;

    private bool _active;
    private Vector3 _targetPos;
    private MeshInstance3D _meshInstance = null!;

    private Vector3[] _pos = [];
    private Vector3[] _prevPos = [];
    private float _segmentLength = .2f;
    private int _iterations = 40;

    private ImmediateMesh _mesh = new();

    public override void _Ready()
    {
        StandardMaterial3D mat = new()
        {
            AlbedoColor = new Color(.15f, .15f, .15f),
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

        _meshInstance = new()
        {
            Mesh = _mesh,
            MaterialOverride = mat,
            Transparency = 1f
        };
        AddChild(_meshInstance);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_active)
            return;

        float dt = (float)delta;
        HandleReel(dt);

        Vector3 startPos = GlobalInstances.Petra.TorsoMarker.GlobalPosition;

        for (int i = 1; i < _pos.Length - 1; i++)
        {
            Vector3 velocity = (_pos[i] - _prevPos[i]) * .99f;
            _prevPos[i] = _pos[i];
            _pos[i] += velocity;
            _pos[i].Y -= 9.8f * dt * dt;
        }

        for (int iter = 0; iter < _iterations; iter++)
        {
            _pos[0] = startPos;
            _pos[^1] = _targetPos;

            for (int i = 0; i < _pos.Length - 1; i++)
            {
                Vector3 diff = _pos[i + 1] - _pos[i];
                float dist = diff.Length();
                if (dist == 0f) continue;

                float error = (dist - _segmentLength) / dist;
                Vector3 offset = diff * error * .5f;

                if (i != 0)
                    _pos[i] += offset;
                if (i + 1 != _pos.Length - 1)
                    _pos[i + 1] -= offset;
            }
        }

        ResolveCollisions();
        UpdateVisuals();
    }

    private void HandleReel(float dt)
    {
        if (!GlobalInstances.Petra.HandsBusyWithHook)
            return;
        
        int segmentCount = _pos.Length - 1;
        if (segmentCount <= 0)
            return;

        float totalLength = _segmentLength * segmentCount;

        if (Input.IsMouseButtonPressed(MouseButton.Left))
            totalLength -= ReelSpeed * dt;
        if (Input.IsMouseButtonPressed(MouseButton.Right))
            totalLength += ReelSpeed * dt;

        totalLength = Mathf.Clamp(totalLength, _minLength, _maxLength);
        _segmentLength = totalLength / segmentCount;
    }

    private void ResolveCollisions()
    {
        PhysicsDirectSpaceState3D space = GetWorld3D().DirectSpaceState;
        PhysicsRayQueryParameters3D query = new() { Exclude = [GlobalInstances.Petra.GetRid()] };

        for (int i = 1; i < _pos.Length - 1; i++)
        {
            query.From = _prevPos[i];
            query.To = _pos[i];
            Dictionary hit = space.IntersectRay(query);

            if (hit.Count > 0)
            {
                Vector3 pos = (Vector3)hit["position"];
                Vector3 normal = (Vector3)hit["normal"];
                _pos[i] = pos + normal * _ropeRadius;
                _prevPos[i] = _pos[i].Lerp(_prevPos[i], .4f);
            }
        }
    }

    private void UpdateVisuals()
    {
        if (_pos.Length < 2)
            return;

        _mesh.ClearSurfaces();
        _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);

        Vector3 prevNormal = Vector3.Up;
        Vector3[][] rings = new Vector3[_pos.Length][];

        for (int i = 0; i < _pos.Length; i++)
        {
            Vector3 tangent = i == 0
                ? (_pos[1] - _pos[0]).Normalized()
                : i == _pos.Length - 1 ? (_pos[i] - _pos[i - 1]).Normalized()
                : (_pos[i + 1] - _pos[i - 1]).Normalized();

            if (tangent.LengthSquared() < .0001f)
                tangent = Vector3.Forward;

            Vector3 binormal = tangent.Cross(prevNormal);
            if (binormal.LengthSquared() < .0001f)
                binormal = tangent.Cross(Vector3.Right);
            binormal = binormal.Normalized();

            Vector3 normal = binormal.Cross(tangent).Normalized();
            prevNormal = normal;

            Vector3 center = ToLocal(_pos[i]);
            rings[i] = new Vector3[_radialSegments + 1];

            for (int j = 0; j <= _radialSegments; j++)
            {
                float angle = (float)j / _radialSegments * Mathf.Tau;
                Vector3 offset = (normal * Mathf.Cos(angle) + binormal * Mathf.Sin(angle)) * _ropeRadius;
                rings[i][j] = center + offset;
            }
        }

        for (int i = 0; i < _pos.Length - 1; i++)
        {
            for (int j = 0; j < _radialSegments; j++)
            {
                Vector3 a = rings[i][j];
                Vector3 b = rings[i + 1][j];
                Vector3 c = rings[i][j + 1];
                Vector3 d = rings[i + 1][j + 1];

                _mesh.SurfaceAddVertex(a);
                _mesh.SurfaceAddVertex(b);
                _mesh.SurfaceAddVertex(c);

                _mesh.SurfaceAddVertex(c);
                _mesh.SurfaceAddVertex(b);
                _mesh.SurfaceAddVertex(d);
            }
        }

        _mesh.SurfaceEnd();
    }

    internal void Activate(Vector3 targetPos)
    {
        _targetPos = targetPos;
        Vector3 startPos = GlobalInstances.Petra.TorsoMarker.GlobalPosition;
        float totalDist = startPos.DistanceTo(_targetPos);

        int segments = Mathf.Max(2, Mathf.RoundToInt(totalDist / .2f));
        _segmentLength = totalDist / segments;
        _pos = new Vector3[segments + 1];
        _prevPos = new Vector3[segments + 1];

        for (int i = 0; i < _pos.Length; i++)
        {
            Vector3 p = startPos.Lerp(_targetPos, (float)i / segments);
            _pos[i] = p;
            _prevPos[i] = p;
        }

        _meshInstance.Transparency = 0f;
        _active = true;
    }

    internal void Deactivate()
    {
        _meshInstance.Transparency = 1f;
        _active = false;
    }
}
