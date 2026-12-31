using Fishing.Core;
using Fishing.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fishing.Game
{
    /// <summary>
    /// 360° 矿石检视器：将矿石举在镜头正前方，带柔和摄影棚补光，
    /// 支持左键拖拽自由旋转、滚轮缩放细看切面光泽，并可直接挂上鱼竿或卖出。
    /// </summary>
    public sealed class OreInspector : MonoBehaviour
    {
        public Transform view;
        public Transform rodPivot;
        public Material oreMaterial;
        public FishingController fishing;

        public bool IsInspecting { get; private set; }
        public OreInstance CurrentOre { get; private set; }

        Transform stage;
        MeshFilter gemFilter;
        MeshRenderer gemRenderer;
        Material gemMat;
        Light keyLight, rimLight;
        Mesh currentMesh;

        float zoomDist = 0.44f;
        float rotX = 14f, rotY = 25f;
        bool dragging;
        Vector3 lastMouse;

        void Awake()
        {
            var go = new GameObject("Ore Inspector Stage");
            stage = go.transform;

            var gemGo = new GameObject("Inspect Gem");
            gemGo.transform.SetParent(stage, false);
            gemFilter = gemGo.AddComponent<MeshFilter>();
            gemRenderer = gemGo.AddComponent<MeshRenderer>();
            gemRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var kGo = new GameObject("Inspect Key Light");
            kGo.transform.SetParent(stage, false);
            kGo.transform.localPosition = new Vector3(-0.35f, 0.35f, -0.35f);
            keyLight = kGo.AddComponent<Light>();
            keyLight.type = LightType.Point;
            keyLight.color = new Color(1f, 0.96f, 0.90f);
            keyLight.range = 3.2f;
            keyLight.intensity = 0.55f;
            keyLight.shadows = LightShadows.None;

            var rGo = new GameObject("Inspect Rim Light");
            rGo.transform.SetParent(stage, false);
            rGo.transform.localPosition = new Vector3(0.35f, -0.15f, 0.30f);
            rimLight = rGo.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.color = new Color(0.75f, 0.90f, 1f);
            rimLight.range = 3.0f;
            rimLight.intensity = 0.60f;
            rimLight.shadows = LightShadows.None;

            stage.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (currentMesh != null) Destroy(currentMesh);
            if (gemMat != null) Destroy(gemMat);
        }

        public void Open(OreInstance ore)
        {
            if (ore == null || ore.Species == null) return;
            CurrentOre = ore;
            IsInspecting = true;
            zoomDist = 0.44f;
            rotX = 14f;
            rotY = 25f;
            dragging = false;

            if (view != null)
            {
                stage.SetParent(view, false);
                stage.localPosition = new Vector3(-0.08f, -0.01f, zoomDist);
                stage.localRotation = Quaternion.identity;
            }

            if (currentMesh != null) Destroy(currentMesh);
            OreSpecies sp = ore.Species;
            currentMesh = OreVisual.BuildOreMesh(ore, 0.82f, false);
            gemFilter.sharedMesh = currentMesh;

            if (gemMat == null && oreMaterial != null)
            {
                gemMat = new Material(oreMaterial);
                gemRenderer.sharedMaterial = gemMat;
            }
            if (gemMat != null)
                gemMat.SetFloat("_EmissionStrength", OreVisual.Glow(ore));

            rimLight.color = Color.Lerp(Color.white, sp.AccentColor, 0.65f);
            stage.gameObject.SetActive(true);
            if (rodPivot != null) rodPivot.gameObject.SetActive(false);

            GameInput.Blocked = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Close()
        {
            if (!IsInspecting) return;
            IsInspecting = false;
            CurrentOre = null;
            dragging = false;
            stage.gameObject.SetActive(false);
            if (rodPivot != null) rodPivot.gameObject.SetActive(true);

            GameInput.Blocked = false;
            if (!GameInput.Scripted)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void Update()
        {
            if (!IsInspecting) return;

            if (GameInput.CancelDown)
            {
                Close();
                return;
            }

            // 鼠标左键在画面左侧/中部区域拖动即可 360° 自由旋转矿石（右侧卡片区留给按钮点击）
            Vector3 mouse = GetMousePos();
            bool inCardArea = mouse.x > Screen.width * 0.68f;

            if (IsLeftDown() && !inCardArea)
            {
                dragging = true;
                lastMouse = mouse;
            }
            if (!IsLeftHeld()) dragging = false;

            if (dragging)
            {
                Vector3 d = mouse - lastMouse;
                lastMouse = mouse;
                rotY -= d.x * 0.45f;
                rotX = Mathf.Clamp(rotX + d.y * 0.45f, -80f, 80f);
            }
            else
            {
                // 未拖拽时缓慢优雅自转，展示每个晶面反光
                rotY += 26f * Time.deltaTime;
            }

            float wheel = GetScrollDelta();
            if (Mathf.Abs(wheel) > 0.001f)
                zoomDist = Mathf.Clamp(zoomDist - wheel * 0.04f, 0.30f, 0.66f);

            stage.localPosition = Vector3.Lerp(stage.localPosition, new Vector3(-0.08f, -0.01f, zoomDist), 1f - Mathf.Exp(-14f * Time.deltaTime));
            gemFilter.transform.localRotation = Quaternion.Euler(rotX, rotY, 0f);
        }

        static Vector3 GetMousePos()
        {
#if ENABLE_INPUT_SYSTEM
            return UnityEngine.InputSystem.Mouse.current != null
                ? (Vector3)UnityEngine.InputSystem.Mouse.current.position.ReadValue()
                : Vector3.zero;
#else
            return Input.mousePosition;
#endif
        }

        static bool IsLeftDown()
        {
#if ENABLE_INPUT_SYSTEM
            return UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        static bool IsLeftHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.isPressed;
#else
            return Input.GetMouseButton(0);
#endif
        }

        static float GetScrollDelta()
        {
#if ENABLE_INPUT_SYSTEM
            return UnityEngine.InputSystem.Mouse.current != null
                ? UnityEngine.InputSystem.Mouse.current.scroll.ReadValue().y / 120f
                : 0f;
#else
            return Input.mouseScrollDelta.y;
#endif
        }
    }
}
