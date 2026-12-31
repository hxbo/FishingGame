using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Fishing.Game
{
    /// <summary>
    /// 集中管理按键，新旧输入系统都能用。
    /// 左键抛竿/收线，右键观察/放线，空格跳跃/提竿，A/D 控竿，R 收回鱼线，Tab 装备，M 切换钓场，Esc 释放鼠标。
    /// </summary>
    public static class GameInput
    {
        /// <summary>打开界面时屏蔽游戏操作。</summary>
        public static bool Blocked;

        /// <summary>自动试玩时改用下面的脚本输入，忽略键盘和鼠标。</summary>
        public static bool Scripted;
        public static bool ScriptPrimaryDown, ScriptPrimaryHeld, ScriptSecondary, ScriptStrike, ScriptMenu, ScriptInteract;
        /// <summary>自动试玩平时不触发睡觉和采矿，走动测试时才打开。</summary>
        public static bool ScriptExplore;
        public static Vector2 ScriptMove, ScriptLook;

        public static bool PrimaryDown => Scripted ? ScriptPrimaryDown : !Blocked && RawPrimaryDown;
        public static bool PrimaryHeld => Scripted ? ScriptPrimaryHeld : !Blocked && RawPrimaryHeld;
        public static bool SecondaryDown => !Scripted && !Blocked && RawSecondaryDown;
        public static bool SecondaryHeld => Scripted ? ScriptSecondary : !Blocked && RawSecondaryHeld;
        public static bool StrikeDown => Scripted ? ScriptStrike : !Blocked && RawStrikeDown;
        public static bool JumpDown => !Scripted && !Blocked && RawJumpDown;
        public static bool RetrieveDown => !Scripted && !Blocked && RawRetrieveDown;
        public static bool InteractDown => Scripted ? ScriptInteract : !Blocked && RawInteractDown;
        public static bool InteractHeld => Scripted ? ScriptInteract : !Blocked && RawInteractHeld;
        public static bool InteractUp => !Scripted && !Blocked && RawInteractUp;
        public static bool ToolSwitchDown => !Scripted && !Blocked && (RawSecondaryDown || RawToolSwitchDown);
        public static bool InspectDown => !Scripted && !Blocked && RawInspectDown;
        public static bool MapDown => !Scripted && !Blocked && RawMapDown;
        public static bool MenuDown => Scripted ? ScriptMenu : RawMenuDown;
        public static bool CancelDown => !Scripted && RawCancelDown;
        public static bool FullscreenDown => !Scripted && RawFullscreenDown;
        public static Vector2 Move => Scripted ? ScriptMove : Blocked ? Vector2.zero : RawMove;
        public static Vector2 Look => Scripted ? ScriptLook : Blocked ? Vector2.zero : RawLook;

#if ENABLE_INPUT_SYSTEM
        static bool RawPrimaryDown => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        static bool RawPrimaryHeld => Mouse.current != null && Mouse.current.leftButton.isPressed;
        static bool RawSecondaryDown => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
        static bool RawSecondaryHeld => Mouse.current != null && Mouse.current.rightButton.isPressed;
        static bool RawStrikeDown => Down(Key.Space);
        static bool RawJumpDown => Down(Key.Space);
        static bool RawRetrieveDown => Down(Key.R);
        static bool RawInteractDown => Down(Key.E);
        static bool RawInteractHeld => Keyboard.current != null && Keyboard.current[Key.E].isPressed;
        static bool RawInteractUp => Keyboard.current != null && Keyboard.current[Key.E].wasReleasedThisFrame;
        static bool RawToolSwitchDown => Down(Key.Q);
        static bool RawInspectDown => Down(Key.F);
        static bool RawMapDown => Down(Key.M);
        static bool RawMenuDown => Down(Key.Tab);
        static bool RawCancelDown => Down(Key.Escape);
        static bool RawFullscreenDown => Down(Key.F11);

        static Vector2 RawMove => new Vector2(Axis(Key.A, Key.D), Axis(Key.S, Key.W));

        /// <summary>鼠标移动，单位为像素。</summary>
        static Vector2 RawLook => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;

        static bool Down(Key key) => Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;

        static float Axis(Key negative, Key positive)
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return 0f;
            return (keyboard[positive].isPressed ? 1f : 0f) - (keyboard[negative].isPressed ? 1f : 0f);
        }
#else
        static bool RawPrimaryDown => Input.GetMouseButtonDown(0);
        static bool RawPrimaryHeld => Input.GetMouseButton(0);
        static bool RawSecondaryDown => Input.GetMouseButtonDown(1);
        static bool RawSecondaryHeld => Input.GetMouseButton(1);
        static bool RawStrikeDown => Input.GetKeyDown(KeyCode.Space);
        static bool RawJumpDown => Input.GetKeyDown(KeyCode.Space);
        static bool RawRetrieveDown => Input.GetKeyDown(KeyCode.R);
        static bool RawInteractDown => Input.GetKeyDown(KeyCode.E);
        static bool RawInteractHeld => Input.GetKey(KeyCode.E);
        static bool RawInteractUp => Input.GetKeyUp(KeyCode.E);
        static bool RawToolSwitchDown => Input.GetKeyDown(KeyCode.Q);
        static bool RawInspectDown => Input.GetKeyDown(KeyCode.F);
        static bool RawMapDown => Input.GetKeyDown(KeyCode.M);
        static bool RawMenuDown => Input.GetKeyDown(KeyCode.Tab);
        static bool RawCancelDown => Input.GetKeyDown(KeyCode.Escape);
        static bool RawFullscreenDown => Input.GetKeyDown(KeyCode.F11);

        static Vector2 RawMove => new Vector2(Axis(KeyCode.A, KeyCode.D), Axis(KeyCode.S, KeyCode.W));

        // 旧输入系统的鼠标轴默认带 0.05 的灵敏度，换算回像素。
        static Vector2 RawLook => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 20f;

        static float Axis(KeyCode negative, KeyCode positive) =>
            (Input.GetKey(positive) ? 1f : 0f) - (Input.GetKey(negative) ? 1f : 0f);
#endif
    }
}
