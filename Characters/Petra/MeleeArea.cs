using Godot;
using Petra.Characters;
using Petra.Characters.NewEnemy;
using Petra.Types;
using Petra.Utils.BulletReactors;

internal sealed partial class MeleeArea : Area3D
{
    [Export] private int _meleeDamage = 70;

    internal bool HitThisAnim;

    internal CollisionShape3D CollisionShape = null!;

    public override void _EnterTree()
    {
        BodyEntered += Hit;
        AreaEntered += Hit;
    }
    
    public override void _Ready()
        => CollisionShape = GetChild<CollisionShape3D>(0);

    public override void _ExitTree()
    {
        BodyEntered -= Hit;
        AreaEntered -= Hit;
    }


    private void Hit(Node node)
    {
        if (HitThisAnim)
            return;
        HitThisAnim = node is Hurtbox or IBreakable;
        if (node is Hurtbox hurtbox)
            hurtbox.TakeDamage(new Attack(
                Attack.AttackType.Area,
                _meleeDamage,
                (hurtbox.GlobalPosition - GlobalPosition).Normalized() * 10f,
                hurtbox.GlobalPosition
            )
        );
        if (node is IBreakable breakable)
            _ = breakable.GetBreaker().Break(CollisionShape.GlobalPosition, -CollisionShape.GlobalBasis.Z);
    }
}
