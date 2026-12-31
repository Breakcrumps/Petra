using Godot;
using Petra.Types;

namespace Petra.Characters;

internal interface IDamageable
{
  Vector3 GlobalPosition { get; }
  int GetHealth();
  void TakeDamage(Attack attack);
}
