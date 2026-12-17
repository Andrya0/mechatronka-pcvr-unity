using UnityEngine;
using UnityEngine.InputSystem;
using Unity.XR.CoreUtils;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace Mechatronka
{
    public struct PilotInput
    {
        public float Yaw, Pitch;
        public bool Fire, Accept, Pause, Recharge, Scan;
        public int VolumeStep;
    }

    public sealed class InputRig
    {
        public Camera Camera { get; }
        public Transform RightHand { get; }
        public bool IsVr { get; private set; }
        public bool HeadTracked { get; private set; }
        public bool RightAimTracked { get; private set; }
        public float Yaw { get; private set; }
        public float Pitch { get; private set; } = 7;
        float yawOffset;
        bool wasFire, wasPause, wasReload, wasScan;
        bool xrInputArmed;
        int previousStick;
        UnityEngine.XR.InputDevice hand;
        readonly HapticImpulsePlayer haptic;
        public Transform Root { get; }

        public InputRig(Vector3 position, Quaternion rotation, bool cockpit)
        {
            Root = new GameObject("XR Origin / Desktop Station").transform;
            Root.gameObject.SetActive(false);
            Root.SetPositionAndRotation(position, rotation);
            var cameraObject = new GameObject("Operator Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            var offset = Foundry.Node("Tracking offset", Root, Vector3.zero);
            cameraObject.transform.SetParent(offset, false);
            Camera = cameraObject.GetComponent<Camera>();
            Camera.nearClipPlane = .045f;
            Camera.farClipPlane = 1700;
            Camera.fieldOfView = cockpit ? 62 : 49;
            Camera.allowHDR = false;
            Camera.clearFlags = CameraClearFlags.Skybox;
            Camera.allowMSAA = true;
            var origin = Root.gameObject.AddComponent<XROrigin>();
            origin.Camera = Camera;
            origin.CameraFloorOffsetObject = offset.gameObject;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            origin.CameraYOffset = 0;
            RightHand = new GameObject("Right Controller Pose").transform;
            RightHand.SetParent(Root, false);
            haptic = RightHand.gameObject.AddComponent<HapticImpulsePlayer>();
            haptic.hapticOutput = new XRInputHapticImpulseProvider("Right hand", inputSourceMode: XRInputHapticImpulseProvider.InputSourceMode.InputAction);
            haptic.hapticOutput.inputAction.AddBinding("<XRController>{RightHand}/haptic");
            Root.gameObject.SetActive(true);
        }

        public PilotInput Read(bool live, bool cockpit)
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            RightAimTracked = false;
            bool tracked = head.TryGetFeatureValue(CommonUsages.isTracked, out bool isTracked) && isTracked;
            bool useVr = XrSession.ObserveTracking(XRSettings.isDeviceActive || tracked);
            if (!IsVr && useVr)
                Camera.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            IsVr = useVr;
            HeadTracked = tracked && ApplyHeadPose(head);
            if (IsVr)
            {
                hand = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
                hand.TryGetFeatureValue(CommonUsages.devicePosition, out var handPosition);
                bool validAim = hand.TryGetFeatureValue(CommonUsages.deviceRotation, out var handRotation);
                RightAimTracked = validAim && hand.TryGetFeatureValue(CommonUsages.isTracked, out bool handTracked) && handTracked;
                if (!HeadTracked || !RightAimTracked)
                {
                    xrInputArmed = false;
                    previousStick = 0;
                    return new PilotInput { Yaw = Yaw, Pitch = Pitch };
                }
                RightHand.SetLocalPositionAndRotation(handPosition, handRotation);
                hand.TryGetFeatureValue(CommonUsages.triggerButton, out bool fire);
                hand.TryGetFeatureValue(CommonUsages.primaryButton, out bool reload);
                hand.TryGetFeatureValue(CommonUsages.secondaryButton, out bool pause);
                hand.TryGetFeatureValue(CommonUsages.gripButton, out bool scan);
                hand.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 stick);
                int stickDirection = stick.x > .65f ? 1 : stick.x < -.65f ? -1 : 0;
                xrInputArmed |= !fire && !reload && !pause && !scan && stickDirection == 0;
                var angles = handRotation * Vector3.forward;
                float controllerYaw = Mathf.Atan2(angles.x, angles.z) * Mathf.Rad2Deg;
                if (xrInputArmed && scan && !wasScan && live) yawOffset = Servo.Wrap(Yaw - controllerYaw);
                Yaw = Servo.Wrap(controllerYaw + yawOffset);
                Pitch = Mathf.Asin(Mathf.Clamp(angles.y, -1, 1)) * Mathf.Rad2Deg;
                var command = new PilotInput { Yaw = Yaw, Pitch = Pitch, Fire = xrInputArmed && fire,
                    Accept = xrInputArmed && fire && !wasFire, Pause = xrInputArmed && pause && !wasPause,
                    Recharge = xrInputArmed && reload && !wasReload,
                    VolumeStep = xrInputArmed && stickDirection != previousStick ? stickDirection : 0 };
                wasFire = fire;
                wasPause = pause;
                wasReload = reload;
                wasScan = scan;
                previousStick = stickDirection;
                return command;
            }

            if (live && cockpit)
            {
                Vector2 delta = mouse?.delta.ReadValue() ?? Vector2.zero;
                Yaw = Servo.Wrap(Yaw + delta.x * .16f);
                Pitch = Mathf.Clamp(Pitch + delta.y * .145f, -19, 72);
            }

            return new PilotInput {
                Yaw = Yaw, Pitch = Pitch,
                Fire = mouse?.leftButton.isPressed == true,
                Accept = keyboard?.enterKey.wasPressedThisFrame == true || keyboard?.spaceKey.wasPressedThisFrame == true,
                Pause = keyboard?.escapeKey.wasPressedThisFrame == true,
                Recharge = keyboard?.rKey.wasPressedThisFrame == true,
                Scan = keyboard?.tabKey.wasPressedThisFrame == true
            };
        }

        public void RefreshHeadPose()
        {
            if (!IsVr) return;
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && tracked)
                ApplyHeadPose(head);
        }

        bool ApplyHeadPose(UnityEngine.XR.InputDevice head)
        {
            if (!head.TryGetFeatureValue(CommonUsages.centerEyeRotation, out Quaternion rotation)
                && !head.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation))
                return false;

            var cameraTransform = Camera.transform;
            if (!head.TryGetFeatureValue(CommonUsages.centerEyePosition, out Vector3 position)
                && !head.TryGetFeatureValue(CommonUsages.devicePosition, out position))
                position = cameraTransform.localPosition;

            cameraTransform.SetLocalPositionAndRotation(position, rotation);
            return true;
        }

        public void Haptics()
        {
            if (IsVr && !haptic.SendHapticImpulse(.3f, .065f)
                && hand.TryGetHapticCapabilities(out var capabilities) && capabilities.supportsImpulse)
                hand.SendHapticImpulse(0, .3f, .065f);
        }

        public void CenterDesktop(float yaw)
        {
            if (IsVr) return;
            Yaw = yaw;
            Pitch = 12;
        }

        public void FrameDesktop(Emitter emitter)
        {
            if (IsVr) return;
            Vector3 eye = emitter.DesktopEye;
            Camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(emitter.SightPoint - eye));
        }
    }
}
