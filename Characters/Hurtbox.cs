using Godot;
using Petra.Types;

namespace Petra.Characters;

[GlobalClass]
internal sealed partial class Hurtbox : Area3D
{
    private enum HurtboxType { Limb, Body, Head }
    [Export] private HurtboxType _type;

    private IDamageable _damageReceiver = null!;

    public override void _Ready()
        => _damageReceiver = GetOwner<IDamageable>();

    public void TakeDamage(Attack attack)
    {
        _damageReceiver.TakeDamage(_type switch
        {
            HurtboxType.Limb => new Attack(attack.Type, (int)(attack.Damage * .7f), attack.Impulse, attack.Position),
            HurtboxType.Head => new Attack(attack.Type, _damageReceiver.GetHealth(), attack.Impulse, attack.Position),
            _ => attack
        });
    }
}