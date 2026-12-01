using UnityEngine;

/// <summary>
/// Handles player walking, sprinting, jumping (without self-collider ground bugs), dodge dash, and gravity.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    public PlayerSettings settings;

    [Header("Fallback Movement")]
    public float speed = 5.5f;
    public float sprintSpeed = 9f;
    public float gravity = -18f;
    public float jumpHeight = 1.8f;

    [Header("Ground Check")]
    public Transform groundCheck;
    public float groundDistance = 0.28f;
    public LayerMask groundMask = ~0;

    private readonly Collider[] groundOverlapHits = new Collider[12];
    private CharacterController controller;
    private PlayerStats stats;
    private Vector3 velocity;
    private bool isGrounded;
    private float lastJumpTime = -10f;

    private float dodgeEndTime = -10f;
    private float nextDodgeTime;
    private Vector3 dodgeDir;

    public bool IsDodging => Time.time < dodgeEndTime;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        stats = GetComponent<PlayerStats>();

        int playerLayer = LayerMask.NameToLayer("Player");
        if (playerLayer >= 0)
        {
            if (gameObject.layer == 0)
            {
                gameObject.layer = playerLayer;
            }
            groundMask &= ~(1 << playerLayer);
        }
    }

    private void Update()
    {
        if (GameHUD.IsMenuOpen)
        {
            ApplyGravityOnly();
            return;
        }

        UpdateGroundedState();

        if (isGrounded && velocity.y < 0f)
        {
            velocity.y = -2f;
        }

        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");
        Vector3 move = Vector3.ClampMagnitude(transform.right * x + transform.forward * z, 1f);

        if ((Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.C)) && Time.time >= nextDodgeTime && !IsDodging)
        {
            float dodgeCost = settings != null ? settings.dodgeStaminaCost : 22f;
            if (stats == null || stats.UseStamina(dodgeCost))
            {
                float dur = settings != null ? settings.dodgeDuration : 0.18f;
                float cd = settings != null ? settings.dodgeCooldown : 0.7f;
                dodgeEndTime = Time.time + dur;
                nextDodgeTime = Time.time + cd;
                dodgeDir = move.sqrMagnitude > 0.05f ? move.normalized : transform.forward;
            }
        }

        if (IsDodging)
        {
            float dSpeed = settings != null ? settings.dodgeSpeed : 13f;
            controller.Move(dodgeDir * (dSpeed * Time.deltaTime));
            ApplyGravityOnly();
            return;
        }

        bool wantsSprint = Input.GetKey(KeyCode.LeftShift) && move.sqrMagnitude > 0.05f && isGrounded;
        float walk = settings != null ? settings.walkSpeed : speed;
        float sprint = settings != null ? settings.sprintSpeed : sprintSpeed;
        float drain = settings != null ? settings.sprintStaminaCost : 22f;

        bool canSprint = wantsSprint && (stats == null || stats.UseStamina(drain * Time.deltaTime));
        float currentSpeed = canSprint ? sprint : walk;

        controller.Move(move * (currentSpeed * Time.deltaTime));

        if (Input.GetButtonDown("Jump") && isGrounded)
        {
            float jHeight = settings != null ? settings.jumpHeight : jumpHeight;
            float g = settings != null ? settings.gravity : gravity;
            velocity.y = Mathf.Sqrt(jHeight * -2f * g);
            lastJumpTime = Time.time;
            isGrounded = false;
        }

        ApplyGravityOnly();
    }

    public void ResetVelocity()
    {
        velocity = Vector3.zero;
        dodgeEndTime = -10f;
    }

    private void UpdateGroundedState()
    {
        // Prevent instant re-grounding on the frame a jump starts.
        if (Time.time - lastJumpTime < 0.15f && velocity.y > 0f)
        {
            isGrounded = false;
            return;
        }

        Vector3 checkPos = groundCheck != null && groundCheck != transform
            ? groundCheck.position
            : transform.position + controller.center + Vector3.down * (controller.height * 0.5f - controller.radius + 0.06f);

        int mask = groundMask.value == 0 ? GroundSnap.GetGroundMask() : groundMask.value;
        int hitCount = Physics.OverlapSphereNonAlloc(checkPos, groundDistance, groundOverlapHits, mask, QueryTriggerInteraction.Ignore);

        bool sphereHit = false;
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = groundOverlapHits[i];
            if (col == null || col == controller) continue;
            if (col.transform.IsChildOf(transform)) continue;
            sphereHit = true;
            break;
        }

        isGrounded = (controller.isGrounded && velocity.y <= 0.1f) || sphereHit;
    }

    private void ApplyGravityOnly()
    {
        float g = settings != null ? settings.gravity : gravity;
        velocity.y += g * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
    }
}
