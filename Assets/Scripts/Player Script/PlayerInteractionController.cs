using UnityEngine;

[DisallowMultipleComponent]
public class PlayerInteractionController : MonoBehaviour
{
    Player player;
    PlayerMovement movement;
    PlayerEquipmentController equipmentController;
    StatusUI statusUI;
    InteractUI interactUI;
    ShopUI shopUI;
    PlayTimeUI playTimeUI;

    GameObject nearObject;
    bool tryOnShop;

    public void Initialize(Player player, PlayerMovement movement, PlayerEquipmentController equipmentController, StatusUI statusUI, InteractUI interactUI, ShopUI shopUI, PlayTimeUI playTimeUI)
    {
        this.player = player;
        this.movement = movement;
        this.equipmentController = equipmentController;
        this.statusUI = statusUI;
        this.interactUI = interactUI;
        this.shopUI = shopUI;
        this.playTimeUI = playTimeUI;
    }

    public void Tick(PlayerInputHandler inputHandler)
    {
        if (inputHandler == null || !inputHandler.InteractionPressed)
            return;

        if (nearObject != null && (movement == null || !movement.isDodge))
            InteractWithNearObject();

        if (tryOnShop && shopUI != null && CanOpenShop())
            shopUI.OnShop();
    }

    bool CanOpenShop()
    {
        return playTimeUI == null || playTimeUI.IsReadyTime || shopUI.IsOpen;
    }

    public void OnTriggerStay(Collider other)
    {
        if (other.gameObject.layer == GameLayers.Weapon && other.TryGetComponent(out Item item))
        {
            nearObject = other.gameObject;

            if (interactUI != null)
                interactUI.OnPanel(other.transform.position, item.weaponValue, "Weapon");
        }

        if (other.gameObject.layer == GameLayers.Shop)
            tryOnShop = true;
    }

    public void OnTriggerExit(Collider other)
    {
        if (other.gameObject.layer == GameLayers.Weapon)
            nearObject = null;

        if (interactUI != null)
            interactUI.OffPanel();

        if (other.gameObject.layer == GameLayers.Shop)
            tryOnShop = false;
    }

    void InteractWithNearObject()
    {
        if (nearObject.gameObject.layer != GameLayers.Weapon || !nearObject.TryGetComponent(out Item item))
            return;

        if (equipmentController != null)
            equipmentController.TryAddWeaponToInventory(item);
        if (item.type == Item.Type.Grenade)
        {
            player.AddResource(PlayerResourceType.Grenade, item.amount);

            if (statusUI != null)
                statusUI.GrenadeUpdate();
        }

        if (interactUI != null)
            interactUI.OffPanel();

        Destroy(nearObject);
        nearObject = null;
    }
}
