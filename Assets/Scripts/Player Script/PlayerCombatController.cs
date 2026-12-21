using UnityEngine;

[DisallowMultipleComponent]
public class PlayerCombatController : MonoBehaviour
{
    Player player;
    PlayerMovement movement;
    StatusUI statusUI;
    LevelUpUI levelUpUI;
    Animator playerAnimator;
    AudioClip reloadSound;

    float attackDelay;
    bool isAttackReady;
    Weapon reloadingWeapon;

    public void Initialize(Player player, PlayerMovement movement, StatusUI statusUI, LevelUpUI levelUpUI, Animator playerAnimator, AudioClip reloadSound)
    {
        this.player = player;
        this.movement = movement;
        this.statusUI = statusUI;
        this.levelUpUI = levelUpUI;
        this.playerAnimator = playerAnimator;
        this.reloadSound = reloadSound;
    }

    public void Tick(PlayerInputHandler inputHandler, bool isSwap, bool isTurretGunEquipped)
    {
        if (player == null || inputHandler == null)
            return;

        TryFineSight(inputHandler);
        Attack(inputHandler, isSwap, isTurretGunEquipped);
        Reload(inputHandler, isSwap);
    }

    void TryFineSight(PlayerInputHandler inputHandler)
    {
        if (player.equipWeapon != null && player.equipWeapon.type == Weapon.Type.Range && inputHandler.FineSightPressed)
            player.equipWeapon.FineSight();
    }

    void Attack(PlayerInputHandler inputHandler, bool isSwap, bool isTurretGunEquipped)
    {
        if (isTurretGunEquipped || player.equipWeapon == null)
            return;

        attackDelay += Time.deltaTime;
        isAttackReady = player.equipWeapon.rate <= attackDelay;

        if (!inputHandler.AttackHeld || !isAttackReady || isSwap || (levelUpUI != null && levelUpUI.onPanel))
            return;

        player.isAttack = true;

        if (player.equipWeapon.type == Weapon.Type.Grenade)
            ThrowGrenade();
        else if (player.equipWeapon.type == Weapon.Type.Range)
            FireRangeWeapon();
    }

    void ThrowGrenade()
    {
        if (player.Grenades <= 0)
            return;

        if (!player.equipWeapon.Use())
            return;

        if (playerAnimator != null)
            playerAnimator.SetTrigger("onSwing");

        Invoke(nameof(AttackOut), 0.7f);
        player.TrySpendResource(PlayerResourceType.Grenade, 1);

        if (statusUI != null)
            statusUI.GrenadeUpdate();

        attackDelay = 0;
    }

    void FireRangeWeapon()
    {
        if (!player.equipWeapon.Use())
            return;

        if (playerAnimator != null)
            playerAnimator.SetTrigger("onShot");

        Invoke(nameof(AttackOut), 0.4f);
        attackDelay = 0;
    }

    public void AttackOut()
    {
        if (player != null)
            player.isAttack = false;
    }

    void Reload(PlayerInputHandler inputHandler, bool isSwap)
    {
        if (player.equipWeapon == null)
            return;

        if (!inputHandler.ReloadPressed || isSwap || !isAttackReady || player.isReload || (movement != null && movement.isDodge))
            return;

        if (player.Ammo <= 0)
        {
            Debug.Log("남은 탄알이 없습니다.");
            return;
        }

        if (player.equipWeapon.maxAmmo == player.equipWeapon.curAmmo)
        {
            Debug.Log("이미 장전을 완료하였습니다.");
            return;
        }

        reloadingWeapon = player.equipWeapon;
        reloadingWeapon.PlaySE(reloadSound);

        Animator equipWeaponAnim = reloadingWeapon.GetComponent<Animator>();
        if (equipWeaponAnim != null)
            equipWeaponAnim.SetTrigger("Reload");

        player.isReload = true;
        Invoke(nameof(ReloadOut), 2.5f);
    }

    void ReloadOut()
    {
        if (player == null || reloadingWeapon == null || player.equipWeapon != reloadingWeapon)
        {
            if (player != null)
                player.isReload = false;

            reloadingWeapon = null;
            return;
        }

        int reloadAmmo = reloadingWeapon.maxAmmo - reloadingWeapon.curAmmo;
        int ableAmmo = Mathf.Min(player.Ammo, reloadAmmo);
        reloadingWeapon.curAmmo += ableAmmo;
        player.TrySpendResource(PlayerResourceType.Ammo, ableAmmo);

        if (statusUI != null)
            statusUI.HasBulletTUpdate();

        player.isReload = false;
        reloadingWeapon = null;
    }
}
