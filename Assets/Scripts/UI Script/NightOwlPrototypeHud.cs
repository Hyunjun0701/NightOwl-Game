using TMPro;
using UnityEngine;

public class NightOwlPrototypeHud : MonoBehaviour
{
    [SerializeField] Player player;
    [SerializeField] HpManager coreHp;
    [SerializeField] PlayTimeUI playTimeUI;

    [SerializeField] TextMeshProUGUI objectiveText;
    [SerializeField] TextMeshProUGUI stageText;
    [SerializeField] TextMeshProUGUI coreText;
    [SerializeField] TextMeshProUGUI resourceText;

    public void Configure(Player configuredPlayer, HpManager configuredCoreHp, PlayTimeUI configuredPlayTimeUI)
    {
        player = configuredPlayer;
        coreHp = configuredCoreHp;
        playTimeUI = configuredPlayTimeUI;
        Refresh();
    }

    public void ConfigureTextTargets(TextMeshProUGUI objective, TextMeshProUGUI stage, TextMeshProUGUI core, TextMeshProUGUI resources)
    {
        objectiveText = objective;
        stageText = stage;
        coreText = core;
        resourceText = resources;
        Refresh();
    }

    private void Update()
    {
        Refresh();
    }

    private void Refresh()
    {
        if (objectiveText != null)
            objectiveText.text = "DEFEND THE STEAM ARC CORE";

        if (stageText != null)
        {
            if (playTimeUI == null)
                stageText.text = "SYSTEM // READY";
            else if (playTimeUI.IsGameEnded)
                stageText.text = "SYSTEM // COMPLETE";
            else if (playTimeUI.IsReadyTime)
                stageText.text = $"READY // WAVE {playTimeUI.CurrentStageIndex + 1:00}";
            else
                stageText.text = $"ACTIVE WAVE // {playTimeUI.CurrentStageIndex + 1:00}";
        }

        if (coreText != null)
        {
            int hp = coreHp != null ? coreHp.CurrentHp : 0;
            int maxHp = coreHp != null ? coreHp.MaxHp : 0;
            coreText.text = $"CORE {hp:0000}/{Mathf.Max(1, maxHp):0000}";
        }

        if (resourceText != null)
        {
            int money = player != null ? Mathf.RoundToInt(player.Money) : 0;
            int ammo = player != null ? player.ammo : 0;
            int grenades = player != null ? player.hasGrenades : 0;
            resourceText.text = $"CREDITS {money:0000}  //  AMMO {ammo:000}  //  GREN {grenades:00}";
        }
    }
}
