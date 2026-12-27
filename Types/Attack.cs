using Godot;

namespace Petra.Types;

internal readonly struct Attack
{
  internal readonly int Damage;
  internal readonly Vector3 Impulse;
  internal readonly Vector3 Position;

  internal Attack(int damage, Vector3 impulse, Vector3 position)
  {
    Damage = damage;
    Impulse = impulse;
    Position = position;
  }
}
