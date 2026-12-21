using UnityEngine;

public class CameraMove : MonoBehaviour
{
    public float mouseSensitivity = 100f; // 마우스 감도
    public Transform playerBody; // 플레이어의 Transform 컴포넌트
    public Transform target;

    float yRotation;
    float xRotation;
    void Start()
    {
        // 게임 시작 시에 커서를 숨기고 중앙에 고정
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        
        RotateCamera();
    }

    void RotateCamera()
    {
        float mouseX = Input.GetAxisRaw("Mouse X") * mouseSensitivity * Time.deltaTime;
        float mouseY = Input.GetAxisRaw("Mouse Y") * mouseSensitivity * Time.deltaTime;

        yRotation += mouseX;
        xRotation -= mouseY;

        xRotation = Mathf.Clamp(xRotation, -90f, 90f);

        transform.rotation = Quaternion.Euler(xRotation, yRotation, 0);
        target.transform.rotation = Quaternion.Euler(0, yRotation, 0);

    }
}