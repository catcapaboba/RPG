using UnityEngine;

/// <summary>
/// First-person mouse look with smooth hit-shake feedback and clean cursor locking.
/// </summary>
public class PlayerLook : MonoBehaviour
{
    private static PlayerLook instance;

    public PlayerSettings settings;
    public Transform playerBody;
    public float mouseSensitivity = 2.2f;
    public float maxLookAngle = 80f;

    private float xRotation;
    private float shakeIntensity;
    private bool lastMenuState;

    private void Awake()
    {
        instance = this;
    }

    private void Start()
    {
        if (playerBody == null && transform.parent != null)
        {
            playerBody = transform.parent;
        }

        lastMenuState = GameHUD.IsMenuOpen;
        LockCursor(!lastMenuState);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            LockCursor(!GameHUD.IsMenuOpen);
        }
    }

    private void Update()
    {
        bool menuOpen = GameHUD.IsMenuOpen;
        if (menuOpen != lastMenuState)
        {
            lastMenuState = menuOpen;
            LockCursor(!menuOpen);
        }

        if (menuOpen)
        {
            return;
        }

        float sens = settings != null ? settings.mouseSensitivity : mouseSensitivity;
        float limit = settings != null ? settings.maxLookAngle : maxLookAngle;

        float mouseX = Input.GetAxis("Mouse X") * sens;
        float mouseY = Input.GetAxis("Mouse Y") * sens;

        xRotation = Mathf.Clamp(xRotation - mouseY, -limit, limit);

        Vector3 shakeOffset = Vector3.zero;
        if (shakeIntensity > 0.001f)
        {
            shakeOffset = new Vector3(
                Random.Range(-shakeIntensity, shakeIntensity),
                Random.Range(-shakeIntensity, shakeIntensity),
                0f
            );
            shakeIntensity = Mathf.MoveTowards(shakeIntensity, 0f, Time.deltaTime * 6f);
        }

        transform.localRotation = Quaternion.Euler(xRotation + shakeOffset.x, shakeOffset.y, 0f);

        if (playerBody != null)
        {
            playerBody.Rotate(Vector3.up * mouseX);
        }
    }

    public static void TriggerShake(float intensity)
    {
        if (instance != null)
        {
            instance.shakeIntensity = Mathf.Max(instance.shakeIntensity, intensity);
        }
    }

    public static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
