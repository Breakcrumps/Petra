using Godot;
using Petra.Characters.Petra.Components;

namespace Petra.Characters.Petra;

internal sealed partial class HealPlayer : Node
{
  [Export] private PetraCamera _camera = null!;
  [Export] private PackedScene _syringeScene = null!;

  private PetraChar _petra = null!;

  private RigidBody3D? _curInstance;

  internal bool Playing;

  public override void _Ready()
  {
    _petra = GetParent<PetraChar>();
  }

  private void ThrowAway()
  {
    _curInstance!.Freeze = false;
    _curInstance.ApplyCentralImpulse(2f * new Vector3(1f, 2f, -2f).Normalized());
    _curInstance.Reparent(GetTree().Root);
    _curInstance.GetChild(0).GetChild(0).GetChild<MeshInstance3D>(0).Layers = 1;
    _curInstance = null;
    Playing = false;
  }

  internal void PlayHeal()
  {
    if (_curInstance is not null)
      return;
    
    Playing = true;

    _curInstance = _syringeScene.Instantiate<RigidBody3D>();
    _camera.AddChild(_curInstance);

    _curInstance.Position = new Vector3(.9f, -1.1f, .2f);
    _curInstance.Rotation = new Vector3(Mathf.Pi / 2f, Mathf.Pi / 12f, -Mathf.Pi / 3f);
    _curInstance.Freeze = true;

    Tween tween = CreateTween();
    tween.SetParallel(true);

    Vector3 initRot = new(0f, 0f, Mathf.Pi / 12f), endRot = new(-Mathf.Pi / 2f, Mathf.Pi / 12f, 0f);

    tween.TweenProperty(_curInstance, "position", new Vector3(0f, -.2f, -.2f), .4)
      .SetTrans(Tween.TransitionType.Quad)
      .SetEase(Tween.EaseType.Out);
    tween.TweenProperty(_curInstance, "rotation", initRot, .4)
      .SetTrans(Tween.TransitionType.Sine)
      .SetEase(Tween.EaseType.Out);

    tween.Chain().TweenProperty(_curInstance, "position", new Vector3(-.1f, -.1f, -.3f), .4)
      .SetTrans(Tween.TransitionType.Quad)
      .SetEase(Tween.EaseType.Out);
    tween.TweenProperty(_curInstance, "rotation", initRot.Lerp(endRot, .9f), .4)
      .SetTrans(Tween.TransitionType.Sine)
      .SetEase(Tween.EaseType.Out);
    
    tween.Chain().TweenProperty(_curInstance, "position", new Vector3(-.09f, -.13f, -.2f), .1)
      .SetTrans(Tween.TransitionType.Quad)
      .SetEase(Tween.EaseType.In);
    tween.TweenProperty(_curInstance, "rotation", endRot, .05)
      .SetTrans(Tween.TransitionType.Sine)
      .SetEase(Tween.EaseType.Out);

    tween.Chain().TweenInterval(.5);
    tween.TweenCallback(Callable.From(() => _petra.Heal(20)));
    tween.Chain().TweenCallback(Callable.From(ThrowAway));
  }
}
