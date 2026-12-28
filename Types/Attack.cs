using Godot;

namespace Petra.Types;

internal readonly struct Attack
{
    internal enum AttackType { Bullet, Area }
    internal readonly AttackType Type;
    
    internal readonly int Damage;
    internal readonly Vector3 Impulse;
    internal readonly Vector3 Position;

    internal Attack(AttackType type, int damage, Vector3 impulse, Vector3 position)
    {
        Type = type;
        Damage = damage;
        Impulse = impulse;
        Position = position;
    }
}
