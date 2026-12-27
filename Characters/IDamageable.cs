using Godot;
using Petra.Types;

namespace Petra.Characters;

internal interface IDamageable
{
  Vector3 GlobalPosition { get; }
  void TakeDamage(Attack attack);
}
