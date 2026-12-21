using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] float moveSpeed;
    [SerializeField] float runSpeed;
    [SerializeField] float jumpPower;
    [SerializeField] float dodgeDelay;
    [SerializeField] Camera followCamera;
    [SerializeField] CrossHairUI crossHair;

    [SerializeField] AudioClip[] walkSound;
    [SerializeField] AudioSource moveSource;

    Animator weaponAnim;

    float delay; // 구르기 쿨타임

    float runPower;
    float hAxis;
    float xAxis;
    bool isRun;
    bool jDown;
    bool isBorder;
    
    public bool isJump;     // 플레이어스크립트에 가져오기 위함.
    public bool isDodge;    // ""
    private bool isWalk;
    private Vector3 lastPos;
    public Vector3 dir;
    Rigidbody rigid;
    Animator anim;
    Player player;

    bool isSourcePlay;
    float SourceRate = 0f;
    void Awake()
    {
        crossHair = FindAnyObjectByType<CrossHairUI>();
        runPower = runSpeed;
        rigid = GetComponent<Rigidbody>();
        player = GetComponent<Player>();
        anim = GetComponentInChildren<Animator>();    
    }

    void Update()
    {
        SourceRate += Time.deltaTime;
        if (SourceRate > 0.35f)
            isSourcePlay = true;

        WeaponAnim();
        GetInput();
        Move();
        Jump();
        Dodge();
        MoveCheck();
        MoveSound();
    }

    void MoveSound()
    {
        if (moveSource == null || walkSound == null || walkSound.Length == 0)
            return;

        if(isWalk && isSourcePlay)
        {
            SourceRate = 0f;
            isSourcePlay = false;
            int randomIndex = UnityEngine.Random.Range(0, walkSound.Length);
            moveSource.clip = walkSound[randomIndex];
            moveSource.Play();
        }
    }

    void GetInput()
    {
        hAxis = Input.GetAxisRaw("Horizontal");
        xAxis = Input.GetAxisRaw("Vertical");
        if(!isJump && !isDodge)
            isRun = Input.GetButton("Run");
        jDown = Input.GetButtonDown("Jump");
    }

    void Move()
    {
        

        dir = transform.right * hAxis + transform.forward * xAxis;


        if (!isBorder) // 벽이 아닐때
            transform.Translate(dir.normalized *(moveSpeed + (isRun ? runPower : 0)) * Time.deltaTime, Space.World);

        if (dir != Vector3.zero)
        {
            if (anim != null)
            {
                anim.SetBool("isMove", true);
                anim.SetFloat("moveSpeed", isRun ? 1 : 0);
            }
        }

        else if (dir == Vector3.zero)
        {
            if (anim != null)
                anim.SetBool("isMove", false);
        }
    }

    void MoveCheck()
    {
        if (!isRun)
        {
            if (Vector3.Distance(lastPos, transform.position) >= 0.01f)
                isWalk = true;
            else
                isWalk = false;

            if (crossHair != null)
            {
                crossHair.Walking(isWalk);
                crossHair.Running(isRun);
            }

            lastPos = transform.position;
        }
        else
        {
            if (crossHair != null)
                crossHair.Running(isRun);

        }
    }

    void Jump()
    { 
        if(jDown && !isJump && !isDodge)
        {
            if (rigid == null)
                return;

            rigid.AddForce(Vector3.up * jumpPower, ForceMode.Impulse);
            isJump = true;
            if (anim != null)
            {
                anim.SetBool("isJump", true);
                anim.SetTrigger("onJump");
            }

            runPower = 0;
            
        }
    }

    void Dodge()
    {
        delay += Time.deltaTime;

        if (Input.GetKeyDown(KeyCode.Z) && !isJump && dodgeDelay <= delay && (player == null || !player.isReload))
        {
            delay = 0;
            moveSpeed *= 2;
            if (anim != null)
                anim.SetTrigger("onDodge");

            isDodge = true;
            runPower = 0;
            Invoke("DodgeOut", 0.4f);
        }
    }

    void DodgeOut()
    {
        moveSpeed *= 0.5f;
        isDodge = false;
        runPower = runSpeed;
    }

    void WeaponAnim()
    {
        if (player != null && player.equipWeapon != null && player.equipWeapon.type == Weapon.Type.Range)
        {
            Weapon equip = player.equipWeapon;
            weaponAnim = equip.GetComponent<Animator>();
            if (weaponAnim != null)
            {
                weaponAnim.SetBool("Walk", isWalk);
                weaponAnim.SetBool("Run", isRun);
            }
        }

    }
    void FreezeRotation()  // 충돌 회전 방지 구문
    {
        if (rigid == null)
            return;

        rigid.angularVelocity = Vector3.zero;
    }
    void StopToWall()
    {
        isBorder = Physics.Raycast(transform.position, transform.forward, 5, GameLayers.WallMask);
    }
    private void FixedUpdate()
    {
        StopToWall();
        FreezeRotation();
    }
    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.tag == "Floor")
        {
            if (anim != null)
                anim.SetBool("isJump", false);

            isJump = false;
            runPower = runSpeed;

        }

    }
    
}

