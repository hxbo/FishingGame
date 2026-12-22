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
        /// <summary>每像素转动的角度。</summary>
        public float sensitivity = 0.08f;
        public float normalFov = 65f;
        public float zoomFov = 30f;

        CharacterController body;
        Vector3 eye;
        float yaw, pitch, fall, stride;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            eye = view.transform.localPosition;
            yaw = transform.eulerAngles.y;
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
            }
            stride += velocity.magnitude * dt;
            fall = body.isGrounded ? -2f : fall - 9.81f * dt;
            body.Move((velocity + Vector3.up * fall) * dt);

            float targetFov = zoom ? zoomFov : normalFov;
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, targetFov, 1f - Mathf.Exp(-8f * dt));

            float t = Time.time;
            float shake = fishing.Shake * fishing.Shake;
            var offset = new Vector3(
                Mathf.Sin(stride * 3.6f) * 0.018f,
                Mathf.Abs(Mathf.Cos(stride * 3.6f)) * 0.03f + Mathf.Sin(t * 1.4f) * 0.004f, 0f);
            view.transform.localPosition = eye + offset;
            view.transform.localRotation = Quaternion.Euler(
                pitch + Noise(0f, t) * shake * 3f, Noise(10f, t) * shake * 3f, Noise(20f, t) * shake * 4f);
        }

        static float Noise(float seed, float t) => Mathf.PerlinNoise(seed, t * 22f) * 2f - 1f;
    }
}
