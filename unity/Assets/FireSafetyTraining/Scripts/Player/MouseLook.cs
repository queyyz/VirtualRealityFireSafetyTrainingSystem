using UnityEngine;

public class MouseLook : MonoBehaviour
{
    public float mouseSensitivity = 200f; // ความไวเมาส์
    public Transform playerBody;         // ตัวละคร Player

    private float xRotation = 0f;

    void Start()
    {
        // ล็อกเมาส์ให้อยู่ตรงกลางหน้าจอและซ่อนเคอร์เซอร์
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        // รับค่าการขยับเมาส์ในแกน X และ Y
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * Time.deltaTime;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * Time.deltaTime;

        // คำนวณการก้ม-เงย (หมุนแกน X)
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f); // ล็อกไม่ให้หมุนคอเกิน 90 องศา (ไม่ให้คอหมุนตีลังกา)

        // หมุนตัวกล้องขึ้น-ลง
        transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

        // หมุนตัวละครซ้าย-ขวา ตามเมาส์
        playerBody.Rotate(Vector3.up * mouseX);
    }
}