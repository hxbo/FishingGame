using UnityEngine;

namespace Fishing.Game
{
    /// <summary>第一人称移动和镜头：转向、呼吸晃动、震动、拉近观察。</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerRig : MonoBehaviour
    {
        public Camera view;
        public FishingController fishing;

        public float walkSpeed = 3.2f;
        public float jumpHeight = 1.15f;
        public float gravity = 20f;
        /// <summary>每像素转动的角度。</summary>
        public float sensitivity = 0.08f;
        public float normalFov = 65f;
        public float zoomFov = 30f;

        CharacterController body;
        Vector3 eye;
        float yaw, pitch, fall, stride;
        float coyoteTimer, jumpBufferTimer, landDip;
        bool wasGrounded = true;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            eye = view.transform.localPosition;
            yaw = transform.eulerAngles.y;
        }

        /// <summary>安全瞬移玩家并同步视角朝向（例如睡醒后站在床边面向门窗）。</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (body != null) body.enabled = false;
            transform.position = position;
            yaw = rotation.eulerAngles.y;
            pitch = 0f;
            fall = 0f;
            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
            landDip = 0f;
            wasGrounded = true;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (body != null) body.enabled = true;
        }

        void Update()
        {
            bool zoom = fishing.State == FishingState.Waiting && GameInput.SecondaryHeld;
            float dt = Time.deltaTime;

            // 拉近时降低灵敏度，手感保持一致。
            Vector2 look = GameInput.Look * (sensitivity * view.fieldOfView / normalFov);
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -75f, 75f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            Vector3 velocity = Vector3.zero;
            if (!fishing.LineOut)
            {
                Vector2 move = Vector2.ClampMagnitude(GameInput.Move, 1f);
                velocity = (transform.right * move.x + transform.forward * move.y) * walkSpeed;
                // 岸边防涉水穿模：探测前方落脚处高度，阻止玩家走入或跳入深水导致镜头穿入水面下方。
                if (velocity.sqrMagnitude > 0.0001f)
                {
                    Vector3 probe = transform.position + velocity.normalized * (body.radius + 0.35f) + Vector3.up * 1.4f;
                    int mask = ~(1 << LayerMask.NameToLayer("Ignore Raycast") | (1 << 4));
                    bool hitGround = Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 6.5f, mask, QueryTriggerInteraction.Ignore);
                    if (!hitGround || hit.point.y < 0.08f)
                    {
                        velocity = Vector3.zero;
                    }
                }
            }

            bool grounded = body.isGrounded;
            if (grounded && !wasGrounded && fall < -3f)
                landDip = Mathf.Clamp(-fall * 0.012f, 0f, 0.14f);
            wasGrounded = grounded;

            coyoteTimer = grounded ? 0.10f : Mathf.Max(0f, coyoteTimer - dt);
            if (fishing.State == FishingState.Idle && GameInput.JumpDown)
                jumpBufferTimer = 0.10f;
            else
                jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - dt);

            if (jumpBufferTimer > 0f && coyoteTimer > 0f && fishing.State == FishingState.Idle)
            {
                fall = Mathf.Sqrt(2f * gravity * jumpHeight);
                coyoteTimer = 0f;
                jumpBufferTimer = 0f;
                grounded = false;
            }
            else if (grounded && fall < 0f)
            {
                fall = -2f;
            }
            else
            {
                fall -= gravity * dt;
            }

            if (grounded) stride += velocity.magnitude * dt;
            CollisionFlags flags = body.Move((velocity + Vector3.up * fall) * dt);
            if ((flags & CollisionFlags.Above) != 0 && fall > 0f) fall = 0f;

            landDip = Mathf.Lerp(landDip, 0f, 1f - Mathf.Exp(-14f * dt));

            float targetFov = zoom ? zoomFov : normalFov;
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, targetFov, 1f - Mathf.Exp(-8f * dt));

            float t = Time.time;
            float shake = fishing.Shake * fishing.Shake;
            var offset = new Vector3(
                Mathf.Sin(stride * 3.6f) * 0.018f,
                Mathf.Abs(Mathf.Cos(stride * 3.6f)) * 0.03f + Mathf.Sin(t * 1.4f) * 0.004f - landDip, 0f);
            view.transform.localPosition = eye + offset;
            view.transform.localRotation = Quaternion.Euler(
                pitch + Noise(0f, t) * shake * 3f, Noise(10f, t) * shake * 3f, Noise(20f, t) * shake * 4f);
        }

        static float Noise(float seed, float t) => Mathf.PerlinNoise(seed, t * 22f) * 2f - 1f;
    }
}
