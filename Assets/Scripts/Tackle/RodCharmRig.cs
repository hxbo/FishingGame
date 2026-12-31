using Fishing.Core;
using Fishing.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fishing.Tackle
{
    /// <summary>
    /// 鱼竿矿石挂坠：将收藏的任意一颗矿石挂在鱼竿握把上方，
    /// 随走动、跳跃和挥竿产生自然物理摆动，高品质矿石还会散发柔和晶芒。
    /// </summary>
    public sealed class RodCharmRig : MonoBehaviour
    {
        public Material oreMaterial;
        public Material metalMaterial;

        Transform pendulum;
        MeshFilter gemFilter;
        MeshRenderer gemRenderer;
        Material gemMatInstance;
        Light gemLight;
        GameObject chainVisual;

        Mesh currentMesh;
        string equippedUid;
        Vector3 prevWorldPos;
        Vector2 swingAngle, swingVel;

        void Awake()
        {
            BuildRig();
        }

        void BuildRig()
        {
            chainVisual = new GameObject("Charm Clasp");
            chainVisual.transform.SetParent(transform, false);
            chainVisual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var mb = new MeshBuilder();
            mb.AddRing(Vector3.zero, 0.013f, 0.0022f, 12);
            Mesh claspMesh = mb.ToMesh("CharmClasp");
            chainVisual.AddComponent<MeshFilter>().sharedMesh = claspMesh;
            var cr = chainVisual.AddComponent<MeshRenderer>();
            cr.sharedMaterial = metalMaterial;
            cr.shadowCastingMode = ShadowCastingMode.Off;

            var pendGo = new GameObject("Charm Pendulum");
            pendGo.transform.SetParent(transform, false);
            pendGo.transform.localPosition = new Vector3(0f, -0.012f, 0f);
            pendulum = pendGo.transform;

            var cordGo = new GameObject("Cord");
            cordGo.transform.SetParent(pendulum, false);
            var cordB = new MeshBuilder();
            cordB.AddTube(Vector3.zero, new Vector3(0f, -0.036f, 0f), 0.0016f, 0.0016f, 6);
            cordGo.AddComponent<MeshFilter>().sharedMesh = cordB.ToMesh("CharmCord");
            var cordR = cordGo.AddComponent<MeshRenderer>();
            cordR.sharedMaterial = metalMaterial;
            cordR.shadowCastingMode = ShadowCastingMode.Off;

            var gemGo = new GameObject("Charm Gem");
            gemGo.transform.SetParent(pendulum, false);
            gemGo.transform.localPosition = new Vector3(0f, -0.056f, 0f);
            gemFilter = gemGo.AddComponent<MeshFilter>();
            gemRenderer = gemGo.AddComponent<MeshRenderer>();
            gemRenderer.shadowCastingMode = ShadowCastingMode.Off;

            if (oreMaterial != null)
            {
                gemMatInstance = new Material(oreMaterial);
                gemRenderer.sharedMaterial = gemMatInstance;
            }

            var lightGo = new GameObject("Charm Glow");
            lightGo.transform.SetParent(gemGo.transform, false);
            gemLight = lightGo.AddComponent<Light>();
            gemLight.type = LightType.Point;
            gemLight.range = 1.6f;
            gemLight.intensity = 0f;
            gemLight.shadows = LightShadows.None;
            gemLight.enabled = false;

            prevWorldPos = transform.position;
            SetOre(null);
        }

        void OnDestroy()
        {
            if (currentMesh != null) Destroy(currentMesh);
            if (gemMatInstance != null) Destroy(gemMatInstance);
        }

        /// <summary>同步当前挂装的矿石；传入 null 则隐藏挂坠。</summary>
        public void SetOre(OreInstance ore)
        {
            string uid = ore != null ? ore.Uid : "";
            if (uid == equippedUid && (ore == null || currentMesh != null)) return;
            equippedUid = uid;

            bool active = ore != null && ore.Species != null;
            if (chainVisual != null) chainVisual.SetActive(active);
            if (pendulum != null) pendulum.gameObject.SetActive(active);
            if (!active) return;

            if (currentMesh != null) Destroy(currentMesh);
            OreSpecies sp = ore.Species;
            // 按克拉数微调挂坠尺寸（3.8cm ~ 5.6cm），保留每颗矿石独有的真实天然形态。
            float sizeFactor = Mathf.Lerp(0.24f, 0.34f, Mathf.InverseLerp(sp.MinCarat, sp.MaxCarat, ore.Carats));
            currentMesh = OreVisual.BuildOreMesh(ore, sizeFactor, false);
            gemFilter.sharedMesh = currentMesh;

            if (gemMatInstance != null) gemMatInstance.SetFloat("_EmissionStrength", OreVisual.Glow(ore));

            if (gemLight != null)
            {
                gemLight.color = Color.Lerp(sp.PrimaryColor, sp.AccentColor, 0.5f);
                gemLight.intensity = ore.Rarity >= 2 ? 0.25f + 0.22f * (ore.Rarity - 1) : 0f;
                gemLight.enabled = gemLight.intensity > 0.01f;
            }
        }

        void LateUpdate()
        {
            if (pendulum == null || !pendulum.gameObject.activeSelf) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0.0001f) return;

            // 用世界位移惯性驱动自然钟摆摇晃（下垂方向始终趋近世界 -Y）。
            Vector3 worldDelta = (transform.position - prevWorldPos) / dt;
            prevWorldPos = transform.position;

            Vector3 localAccel = transform.InverseTransformDirection(worldDelta);
            Vector2 target = new Vector2(
                Mathf.Clamp(localAccel.z * 7f, -26f, 26f),
                Mathf.Clamp(-localAccel.x * 7f, -26f, 26f));

            // 弹簧阻尼摆动
            Vector2 spring = (target - swingAngle) * 38f - swingVel * 5.5f;
            swingVel += spring * dt;
            swingAngle += swingVel * dt;
            swingAngle = Vector2.ClampMagnitude(swingAngle, 34f);

            // 先对齐世界竖直向下，再叠加惯性摆动，让挂坠始终受重力下垂。
            Vector3 localDown = transform.InverseTransformDirection(Vector3.down).normalized;
            Quaternion hang = Quaternion.FromToRotation(Vector3.down, localDown);
            float gentleSpin = Mathf.Sin(Time.time * 1.4f) * 14f;
            pendulum.localRotation = hang * Quaternion.Euler(swingAngle.x, gentleSpin, swingAngle.y);
        }
    }
}
