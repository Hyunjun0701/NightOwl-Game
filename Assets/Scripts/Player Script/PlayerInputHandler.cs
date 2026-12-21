using UnityEngine;

[DisallowMultipleComponent]
public class PlayerInputHandler : MonoBehaviour
{
    public bool InteractionPressed { get; private set; }
    public bool AttackPressed { get; private set; }
    public bool AttackHeld { get; private set; }
    public bool ReloadPressed { get; private set; }
    public bool FineSightPressed { get; private set; }
    public bool TurretGunPressed { get; private set; }

    bool swap1Pressed;
    bool swap2Pressed;
    bool swap3Pressed;
    bool swap4Pressed;

    public void Tick()
    {
        InteractionPressed = Input.GetButtonDown("Interaction");
        AttackPressed = Input.GetButtonDown("Fire1");
        AttackHeld = Input.GetButton("Fire1");
        ReloadPressed = Input.GetButtonDown("Reload");
        FineSightPressed = Input.GetButtonDown("Fire2");
        TurretGunPressed = Input.GetButtonDown("TurretGun");

        swap1Pressed = Input.GetButtonDown("Swap1");
        swap2Pressed = Input.GetButtonDown("Swap2");
        swap3Pressed = Input.GetButtonDown("Swap3");
        swap4Pressed = Input.GetButtonDown("Swap4");
    }

    public bool TryGetPressedWeaponIndex(out int weaponIndex)
    {
        if (swap1Pressed)
        {
            weaponIndex = 0;
            return true;
        }

        if (swap2Pressed)
        {
            weaponIndex = 1;
            return true;
        }

        if (swap3Pressed)
        {
            weaponIndex = 2;
            return true;
        }

        if (swap4Pressed)
        {
            weaponIndex = 3;
            return true;
        }

        weaponIndex = -1;
        return false;
    }
}
