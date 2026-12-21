using UnityEngine;

[DisallowMultipleComponent]
public class PlayerEquipmentController : MonoBehaviour
{
    Player player;
    PlayerDataManager dataManager;
    PlayerMovement movement;
    PlayerInventoryUI inventoryUI;
    Animator playerAnimator;
    GameObject playerArms;
    GameObject turretGun;
    TurretGun turretGunScript;

    bool equipArms = true;

    public bool IsSwap { get; private set; }
    public bool IsTurretGunEquipped { get; private set; }

    public void Initialize(Player player, PlayerDataManager dataManager, PlayerMovement movement, PlayerInventoryUI inventoryUI, Animator playerAnimator, GameObject playerArms, GameObject turretGun)
    {
        this.player = player;
        this.dataManager = dataManager;
        this.movement = movement;
        this.inventoryUI = inventoryUI;
        this.playerAnimator = playerAnimator;
        this.playerArms = playerArms;
        this.turretGun = turretGun;

        turretGunScript = turretGun != null ? turretGun.GetComponent<TurretGun>() : null;
    }

    public void Tick(PlayerInputHandler inputHandler)
    {
        if (inputHandler == null)
            return;

        Swap(inputHandler);
        TurretGunSwap(inputHandler);
        TurretGunSystem(inputHandler);
    }

    public bool TryAddWeaponToInventory(Item pickupItem)
    {
        if (dataManager == null || player == null)
            return false;

        if (dataManager.TryAddWeaponToInventory(pickupItem, player.weapons, player.hasWeapons, out int sourceWeaponIndex))
        {
            if (inventoryUI != null)
                inventoryUI.OnItemImage(sourceWeaponIndex);

            return true;
        }

        return false;
    }

    public void BuyTurret(int turretIndex)
    {
        if (turretGunScript != null)
            turretGunScript.BuyTurret(turretIndex);
    }

    void Swap(PlayerInputHandler inputHandler)
    {
        if (!inputHandler.TryGetPressedWeaponIndex(out int weaponIndex))
            return;

        if (dataManager == null || !dataManager.IsWeaponOwned(weaponIndex))
        {
            EquipArms();
            return;
        }

        if ((movement != null && movement.isDodge) || IsSwap)
            return;

        EquipWeapon(weaponIndex);
    }

    void EquipArms()
    {
        if (IsTurretGunEquipped && turretGun != null)
        {
            turretGun.SetActive(false);
            IsTurretGunEquipped = false;
        }

        if (player.equipWeapon != null)
        {
            player.equipWeapon.gameObject.SetActive(false);
            player.equipWeapon = null;
        }

        if (playerArms != null)
            playerArms.SetActive(true);

        equipArms = true;
    }

    void EquipWeapon(int weaponIndex)
    {
        if (dataManager == null || !dataManager.TryGetWeapon(weaponIndex, out Weapon selectedWeapon))
            return;

        if (equipArms && playerArms != null)
            playerArms.SetActive(false);

        equipArms = false;

        if (IsTurretGunEquipped && turretGun != null)
        {
            turretGun.SetActive(false);
            IsTurretGunEquipped = false;
        }

        if (player.equipWeapon != null)
            player.equipWeapon.gameObject.SetActive(false);

        player.equipWeapon = selectedWeapon;
        player.equipWeapon.gameObject.SetActive(true);

        if (playerAnimator != null)
            playerAnimator.SetTrigger("onSwap");

        IsSwap = true;
        Invoke(nameof(SwapOut), 0.5f);
    }

    void EquipTurretGun()
    {
        if (playerArms != null)
            playerArms.SetActive(false);

        equipArms = false;

        if (player.equipWeapon != null)
        {
            player.equipWeapon.gameObject.SetActive(false);
            player.equipWeapon = null;
        }

        if (turretGun != null)
            turretGun.SetActive(true);

        IsTurretGunEquipped = true;
    }

    void SwapOut()
    {
        IsSwap = false;
    }

    void TurretGunSwap(PlayerInputHandler inputHandler)
    {
        if (inputHandler.TurretGunPressed)
            EquipTurretGun();
    }

    void TurretGunSystem(PlayerInputHandler inputHandler)
    {
        if (!IsTurretGunEquipped || turretGunScript == null)
            return;

        if (inputHandler.AttackPressed)
            turretGunScript.EmplaceTurret();

        if (inputHandler.FineSightPressed)
            turretGunScript.SwapType();
    }
}
