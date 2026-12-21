using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class PlayerHealthController : MonoBehaviour
{
    HpManager hp;
    Rigidbody rigid;
    Material material;
    GameEndUI deadUI;
    PlayTimeUI playTimeUI;

    bool isLobby;

    public void Initialize(HpManager hp, Rigidbody rigid, Material material, GameEndUI deadUI, PlayTimeUI playTimeUI)
    {
        this.hp = hp;
        this.rigid = rigid;
        this.material = material;
        this.deadUI = deadUI;
        this.playTimeUI = playTimeUI;
    }

    public void Tick()
    {
        if (hp == null || hp.hp > 0)
            return;

        if (isLobby)
            return;

        Debug.Log("사망하셨습니다. 게임 종료");

        if (deadUI != null)
        {
            int playTime = playTimeUI != null ? (int)playTimeUI.allPlayTime : 0;
            deadUI.OnPanel("당신은 사망하셨습니다. 게임 종료", playTime);
        }

        isLobby = true;
    }

    public void HandleEnemyTrigger(Collider other)
    {
        if (hp == null || other.gameObject.layer != GameLayers.Enemy || !other.TryGetComponent(out Enemy enemy))
            return;

        Vector3 reactDir = transform.position - other.transform.position;
        hp.TakeDamage(enemy.damage, gameObject);
        StartCoroutine(OnDamage(reactDir));
    }

    public void ResetHealth()
    {
        if (hp != null)
            hp.hp = hp.maxHp;

        isLobby = false;
    }

    IEnumerator OnDamage(Vector3 dir)
    {
        if (material != null)
            material.color = Color.red;

        yield return new WaitForSeconds(0.2f);

        if (rigid != null)
            rigid.AddForce(dir, ForceMode.Impulse);

        if (material != null)
            material.color = Color.white;
    }
}
