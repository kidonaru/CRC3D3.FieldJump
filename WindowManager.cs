using COM3D2.MotionTimelineEditor;
using CrcMove;
using CrcMove.Controller;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CRC3D3.FieldJump
{
    internal sealed class WindowManager : WindowManagerBase
    {
        private CameraMain unlockedCamera;
        private bool clickToRotate;
        private CameraMain blockedCamera;
        private EventSystem blockedEvents;
        private bool? dragFromWindow;

        private static bool InMoveMode =>
            PlayerMoveController.Instance?.playerInput?.currentMode == PlayerInput.Mode.Move;

        protected override void OnAfterUpdate()
        {
            var camera = GameMain.MainCamera;
            if (camera != null && Cursor.lockState == CursorLockMode.Locked && InMoveMode)
            {
                if (unlockedCamera != camera)
                {
                    RestoreCameraMode();
                    unlockedCamera = camera;
                    clickToRotate = camera.clickToRotate;
                }
                Cursor.lockState = CursorLockMode.None;
                camera.clickToRotate = true;
            }

            bool over = windows.Exists(w => w.isShowWnd && MTEUtils.IsMouseOverWindowRect(w.windowRect));
            if (Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2))
                dragFromWindow ??= over;
            else
                dragFromWindow = null;

            if (!(dragFromWindow ?? over) || camera != blockedCamera)
                RestoreCameraInput();
            if ((dragFromWindow ?? over) && camera != null && camera.inputEnabled)
            {
                blockedCamera = camera;
                camera.inputEnabled = false;
            }
            if (!over && dragFromWindow != true)
                RestoreEvents();
            else if (blockedEvents == null && EventSystem.current != null && EventSystem.current.enabled)
            {
                blockedEvents = EventSystem.current;
                blockedEvents.enabled = false;
            }
        }

        protected override void OnBeforeCloseWindows()
        {
            dragFromWindow = null;
            RestoreCameraInput();
            RestoreEvents();
            if (unlockedCamera != null && InMoveMode)
                Cursor.lockState = CursorLockMode.Locked;
            RestoreCameraMode();
        }

        private void RestoreCameraMode()
        {
            if (unlockedCamera != null)
                unlockedCamera.clickToRotate = clickToRotate;
            unlockedCamera = null;
        }

        private void RestoreCameraInput()
        {
            if (blockedCamera != null)
                blockedCamera.inputEnabled = true;
            blockedCamera = null;
        }

        private void RestoreEvents()
        {
            if (blockedEvents != null)
                blockedEvents.enabled = true;
            blockedEvents = null;
        }
    }
}
