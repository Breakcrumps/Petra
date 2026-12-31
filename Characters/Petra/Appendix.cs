using Godot;
using Petra.Static;

namespace Petra.Characters.Petra;

internal sealed partial class Appendix : MeshInstance3D
{
  private bool _active;
  private CylinderMesh _cylinderMesh = null!;
  private Vector3 _targetPos;
  private Marker3D _torsoMarker = null!;

  public override async void _Ready()
  {
    if (Mesh is not CylinderMesh cylinderMesh)
    {
      QueueFree();
      return;
    }

    _cylinderMesh = cylinderMesh;
    Transparency = 1f;
  }

  public override void _PhysicsProcess(double delta)
  {
    if (!_active)
      return;

    Vector3 difVec = _targetPos - GlobalInstances.Petra.TorsoMarker.GlobalPosition;
    _cylinderMesh.Height = difVec.Length();
    GlobalPosition = (_targetPos + GlobalInstances.Petra.TorsoMarker.GlobalPosition) / 2f;
    LookAt(_targetPos);
    RotateObjectLocal(Vector3.Right, Mathf.Pi / 2f);
  }

  internal void Activate(Vector3 targetPos)
  {
    Transparency = 0f;
    _targetPos = targetPos;
    _active = true;
  }

  internal void Deactivate()
  {
    Transparency = 1f;
    _active = false;
  }
}
