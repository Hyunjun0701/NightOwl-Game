using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CrossHairUI : MonoBehaviour
{
    [SerializeField]
    private Animator anim;

    private float gunAccuracy;
    //크로스헤어상태에따른 정확도

    [SerializeField] private GameObject go_CrosshairHUD;
    // 크로스헤어 비활성화를 위한 부모 객체

    public void Walking(bool isWalk)
    {
        if (anim == null)
            return;

        anim.SetBool("walking", isWalk);
    }
    public void Running(bool isRun)
    {
        if (anim == null)
            return;

        anim.SetBool("running", isRun);
    }
    
    public void FireAnim()
    {
        if (anim == null)
            return;

        if (anim.GetBool("walking"))
            anim.SetTrigger("walkFire");
        else
            anim.SetTrigger("idleFire");
    }
}
