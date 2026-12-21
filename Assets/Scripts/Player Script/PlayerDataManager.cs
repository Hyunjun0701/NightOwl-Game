using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class PlayerDataManager : MonoBehaviour
{
    readonly Dictionary<PlayerResourceType, float> resources = new Dictionary<PlayerResourceType, float>();
    readonly Dictionary<int, Weapon> weaponsBySlot = new Dictionary<int, Weapon>();
    readonly Dictionary<int, bool> ownedWeaponsBySlot = new Dictionary<int, bool>();

    [Header("Runtime Data Console")]
    [SerializeField] float currentMoney;
    [SerializeField] int currentAmmo;
    [SerializeField] int currentGrenades;
    [SerializeField] int cachedWeaponSlots;
    [SerializeField] int ownedWeaponSlots;

    public float Money => GetResource(PlayerResourceType.Money);
    public int Ammo => Mathf.RoundToInt(GetResource(PlayerResourceType.Ammo));
    public int Grenades => Mathf.RoundToInt(GetResource(PlayerResourceType.Grenade));

    public void Initialize(GameObject[] weaponObjects, bool[] ownedWeapons, float money, int ammo, int grenades)
    {
        RebuildResourceCache(money, ammo, grenades);
        RebuildWeaponCache(weaponObjects, ownedWeapons);
    }

    public void RebuildResourceCache(float money, int ammo, int grenades)
    {
        resources[PlayerResourceType.Money] = Mathf.Max(0f, money);
        resources[PlayerResourceType.Ammo] = Mathf.Max(0, ammo);
        resources[PlayerResourceType.Grenade] = Mathf.Max(0, grenades);
        SyncDebugSnapshot();
    }

    public void RebuildWeaponCache(GameObject[] weaponObjects, bool[] ownedWeapons)
    {
        weaponsBySlot.Clear();
        ownedWeaponsBySlot.Clear();

        int weaponCount = weaponObjects != null ? weaponObjects.Length : 0;
        int ownedCount = ownedWeapons != null ? ownedWeapons.Length : 0;
        int slotCount = Mathf.Max(weaponCount, ownedCount);

        for (int i = 0; i < slotCount; i++)
        {
            if (i < weaponCount && weaponObjects[i] != null && weaponObjects[i].TryGetComponent(out Weapon weapon))
                weaponsBySlot[i] = weapon;

            ownedWeaponsBySlot[i] = ownedWeapons != null && i < ownedWeapons.Length && ownedWeapons[i];
        }

        SyncDebugSnapshot();
    }

    public float GetResource(PlayerResourceType resourceType)
    {
        return resources.TryGetValue(resourceType, out float value) ? value : 0f;
    }

    public void SetResource(PlayerResourceType resourceType, float value)
    {
        resources[resourceType] = Mathf.Max(0f, value);
        SyncDebugSnapshot();
    }

    public void AddResource(PlayerResourceType resourceType, float amount)
    {
        SetResource(resourceType, GetResource(resourceType) + amount);
    }

    public bool TrySpendResource(PlayerResourceType resourceType, float amount)
    {
        if (amount < 0f || GetResource(resourceType) < amount)
            return false;

        AddResource(resourceType, -amount);
        return true;
    }

    public bool IsWeaponOwned(int weaponIndex)
    {
        return ownedWeaponsBySlot.TryGetValue(weaponIndex, out bool isOwned) && isOwned;
    }

    public bool TryGetWeapon(int weaponIndex, out Weapon weapon)
    {
        return weaponsBySlot.TryGetValue(weaponIndex, out weapon) && weapon != null;
    }

    public bool TryAddWeaponToInventory(Item pickupItem, GameObject[] weaponObjects, bool[] ownedWeapons, out int sourceWeaponIndex)
    {
        sourceWeaponIndex = -1;

        if (pickupItem == null || ownedWeapons == null || weaponObjects == null)
            return false;

        sourceWeaponIndex = pickupItem.weaponValue;
        if (sourceWeaponIndex < 0 || sourceWeaponIndex >= weaponObjects.Length)
            return false;

        for (int slotIndex = 0; slotIndex < ownedWeapons.Length; slotIndex++)
        {
            if (ownedWeapons[slotIndex])
                continue;

            ownedWeapons[slotIndex] = true;

            if (slotIndex < weaponObjects.Length && weaponObjects[slotIndex] != null && weaponObjects[slotIndex].tag != pickupItem.tag)
            {
                GameObject currentSlotWeapon = weaponObjects[slotIndex];
                weaponObjects[slotIndex] = weaponObjects[sourceWeaponIndex];
                weaponObjects[sourceWeaponIndex] = currentSlotWeapon;
            }

            RebuildWeaponCache(weaponObjects, ownedWeapons);
            return true;
        }

        return false;
    }

    void SyncDebugSnapshot()
    {
        currentMoney = Money;
        currentAmmo = Ammo;
        currentGrenades = Grenades;
        cachedWeaponSlots = weaponsBySlot.Count;

        ownedWeaponSlots = 0;
        foreach (bool isOwned in ownedWeaponsBySlot.Values)
        {
            if (isOwned)
                ownedWeaponSlots++;
        }
    }
}
