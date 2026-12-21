using UnityEngine;

[DisallowMultipleComponent]
public class PlayerProgressionController : MonoBehaviour
{
    Player player;
    StatusUI statusUI;
    LevelUpUI levelUpUI;

    public void Initialize(Player player, StatusUI statusUI, LevelUpUI levelUpUI)
    {
        this.player = player;
        this.statusUI = statusUI;
        this.levelUpUI = levelUpUI;
    }

    public void AddExp(float amount)
    {
        if (player == null)
            return;

        player.needExp += amount;

        if (statusUI != null)
            statusUI.expUpdate();

        if (player.needExp < player.maxExp)
            return;

        float overflowExp = player.needExp > player.maxExp ? player.needExp - player.maxExp : 0f;
        LevelUp(overflowExp);
    }

    void LevelUp(float overflowExp)
    {
        if (levelUpUI != null)
            levelUpUI.OnPanel();

        player.level++;
        player.maxExp *= 1.5f;
        player.needExp = overflowExp;

        if (statusUI != null)
        {
            statusUI.LevelUp();
            statusUI.expUpdate();
        }
    }
}
