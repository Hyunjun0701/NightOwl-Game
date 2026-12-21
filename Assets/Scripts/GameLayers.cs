using UnityEngine;

public static class GameLayers
{
    public static readonly int Enemy = LayerMask.NameToLayer("Enemy");
    public static readonly int Player = LayerMask.NameToLayer("Player");
    public static readonly int MainCenter = LayerMask.NameToLayer("MainCenter");
    public static readonly int Turret = LayerMask.NameToLayer("Turret");
    public static readonly int TurretPlace = LayerMask.NameToLayer("TurretPlace");
    public static readonly int Floor = LayerMask.NameToLayer("Floor");
    public static readonly int DeadEnemy = LayerMask.NameToLayer("DeadEnemy");
    public static readonly int Weapon = LayerMask.NameToLayer("Weapon");
    public static readonly int Shop = LayerMask.NameToLayer("Shop");
    public static readonly int Exp = LayerMask.NameToLayer("Exp");
    public static readonly int Money = LayerMask.NameToLayer("Money");

    public static readonly int WallMask = LayerMask.GetMask("Wall");
    public static readonly int WeaponHitIgnoreMask = LayerMask.GetMask("DeadEnemy", "Exp", "Money", "Weapon", "Shop", "Turret");
}
