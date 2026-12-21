using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WeaponManager : MonoBehaviour
{
    [SerializeField] Animator anim;
    
    [SerializeField] Weapon gunWeapon;

    [SerializeField] GameObject crossHairObj; // 정조준시 조준점을 끄기 위한 게임오브젝트.

    private bool isFineSightMode = false;
    [SerializeField] public Vector3 originPos;
    public void FineSight()
    {
        isFineSightMode = !isFineSightMode;
        anim.SetBool("FineSightMode", isFineSightMode);

        if (isFineSightMode)
        {
            StartCoroutine(FineSightActivateCoroutine());
        }
        else
        {
            StartCoroutine(FineSightDeActivateCoroutine());

        }
    }

    IEnumerator FineSightActivateCoroutine()
    {
        while (gunWeapon.transform.localPosition != gunWeapon.fineSightOriginPos)
        {
            crossHairObj.SetActive(false);
            gunWeapon.transform.localPosition = Vector3.Lerp(gunWeapon.transform.localPosition, gunWeapon.fineSightOriginPos, 1);
            yield return null;
        }
    }
    
    IEnumerator FineSightDeActivateCoroutine()
    {
        while (gunWeapon.transform.localPosition != originPos)
        {
            crossHairObj.SetActive(true);
            gunWeapon.transform.localPosition = Vector3.Lerp(gunWeapon.transform.localPosition, originPos, 1);
            yield return null;
        }
    }
}
