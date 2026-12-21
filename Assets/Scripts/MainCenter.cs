using TMPro;
using UnityEngine;

public class MainCenter : MonoBehaviour
{
    [SerializeField] HpManager mainHp;

    [SerializeField] GameEndUI deadUI;
    [SerializeField] PlayTimeUI playTimeUI;

    [SerializeField] TextMeshPro hpText;
    bool isEndGame;
    bool isLobby;

    public void SetHpManager(HpManager hpManager)
    {
        mainHp = hpManager;
    }

    public void Configure(HpManager hpManager, GameEndUI gameEndUI, PlayTimeUI playTime)
    {
        mainHp = hpManager;
        deadUI = gameEndUI;
        playTimeUI = playTime;
    }

    private void Update()
    {
        if (hpText != null && mainHp != null)
            hpText.text = $"{mainHp.hp} / {mainHp.maxHp}";
        IsDead();
    }

    void IsDead()
    {
        if (mainHp != null && mainHp.IsDead)
        {
            isEndGame = true;

            if (isEndGame && !isLobby)
            {
                Debug.Log("사망하셨습니다. 게임 종료");
                if (deadUI != null && playTimeUI != null)
                    deadUI.OnPanel("기지가 파괴되었습니다. 게임 종료", (int)playTimeUI.allPlayTime);
                isLobby = true;
            }
        }
    }
    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.layer == GameLayers.Enemy && other.TryGetComponent(out Enemy enemy))
        {
            mainHp.TakeDamage(enemy.damage, gameObject);
        }
    }

}
