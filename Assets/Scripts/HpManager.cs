using UnityEngine;

public class HpManager : MonoBehaviour
{

    [SerializeField] public int hp;
    [SerializeField] public int maxHp;
    [SerializeField] StatusUI playerStatus;
    [SerializeField] MainCenterUI mainCenterStatus;
    public int CurrentHp => hp;
    public int MaxHp => maxHp;
    public bool IsDead => hp <= 0;

    public void decreaseHp(int amount, GameObject target)
    {
        TakeDamage(amount, target);
    }

    public void TakeDamage(int amount, GameObject target)
    {
        if (amount <= 0)
            return;

        hp -= amount;
        hp = Mathf.Max(hp, 0);

        if (target == null)
            return;

        switch (target.layer)
        {
            case int layer when layer == GameLayers.Player:
                if (playerStatus != null)
                    playerStatus.HpFill();
                break;

            case int layer when layer == GameLayers.MainCenter:
                if (mainCenterStatus != null)
                    mainCenterStatus.HpUpdate();
                break;
        }
    }

    public void increaseHp(int amount)
    {
        Heal(amount);
    }

    public void Heal(int amount)
    {
        if (amount <= 0)
            return;

        hp += amount;
        hp = Mathf.Min(hp, maxHp);
    }

    public void IncreaseMaxHp(int amount)
    {
        if (amount <= 0)
            return;

        maxHp += amount;
        hp = maxHp;
        if (playerStatus != null)
            playerStatus.HpFill();
    }

    public void ResetHp()
    {
        hp = maxHp;
    }

}
