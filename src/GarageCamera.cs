using System;
using IVSDKDotNet.Native;

namespace LibertyCityCustomsPlus
{
    public enum CameraPreset
    {
        Overview,
        Paint,
        WheelsSide,
        RearExhaust,
        FrontEngine,
        LowNeon
    }

    public class GarageCamera
    {
        private readonly Config _cfg;
        private int _cam = 0;
        private bool _active;

        private float _yaw;
        private float _pitch;
        private float _dist;
        private float _fov;
        private float _targetOffsetY;
        private float _targetOffsetZ;

        private float _goalYaw;
        private float _goalPitch;
        private float _goalDist;
        private float _goalFov;
        private float _goalTargetOffsetY;
        private float _goalTargetOffsetZ;

        private float _carBaseHeadingRad;

        public bool IsActive { get { return _active; } }

        public GarageCamera(Config cfg)
        {
            _cfg = cfg;
        }

        public void Activate(int vehHandle)
        {
            if (vehHandle == 0 || !Natives.DOES_VEHICLE_EXIST(vehHandle))
                return;

            float headingDeg = 0f;
            Natives.GET_CAR_HEADING(vehHandle, out headingDeg);
            _carBaseHeadingRad = headingDeg * (float)(Math.PI / 180.0);

            if (_cam == 0 || !Natives.DOES_CAM_EXIST(_cam))
            {
                Natives.CREATE_CAM(14, out _cam);
            }

            SetPreset(CameraPreset.Overview);
            _yaw = _goalYaw;
            _pitch = _goalPitch;
            _dist = _goalDist;
            _fov = _goalFov;
            _targetOffsetY = _goalTargetOffsetY;
            _targetOffsetZ = _goalTargetOffsetZ;

            Natives.SET_CAM_ACTIVE(_cam, true);
            Natives.SET_CAM_PROPAGATE(_cam, true);
            _active = true;

            Update(vehHandle, 0f, 0f, 0f, 0.016f);
        }

        public void SetPreset(CameraPreset preset)
        {
            switch (preset)
            {
                case CameraPreset.Overview:
                    _goalYaw = -0.62f;
                    _goalPitch = 0.24f;
                    _goalDist = 5.4f;
                    _goalFov = 50f;
                    _goalTargetOffsetY = 0.0f;
                    _goalTargetOffsetZ = 0.25f;
                    break;
                case CameraPreset.Paint:
                    _goalYaw = -0.95f;
                    _goalPitch = 0.36f;
                    _goalDist = 5.1f;
                    _goalFov = 48f;
                    _goalTargetOffsetY = 0.0f;
                    _goalTargetOffsetZ = 0.35f;
                    break;
                case CameraPreset.WheelsSide:
                    _goalYaw = -1.52f;
                    _goalPitch = 0.10f;
                    _goalDist = 4.5f;
                    _goalFov = 44f;
                    _goalTargetOffsetY = 0.0f;
                    _goalTargetOffsetZ = -0.15f;
                    break;
                case CameraPreset.RearExhaust:
                    _goalYaw = -2.62f;
                    _goalPitch = 0.14f;
                    _goalDist = 4.2f;
                    _goalFov = 46f;
                    _goalTargetOffsetY = -1.1f;
                    _goalTargetOffsetZ = 0.0f;
                    break;
                case CameraPreset.FrontEngine:
                    _goalYaw = -0.35f;
                    _goalPitch = 0.30f;
                    _goalDist = 4.4f;
                    _goalFov = 46f;
                    _goalTargetOffsetY = 0.9f;
                    _goalTargetOffsetZ = 0.15f;
                    break;
                case CameraPreset.LowNeon:
                    _goalYaw = -1.18f;
                    _goalPitch = 0.04f;
                    _goalDist = 4.9f;
                    _goalFov = 50f;
                    _goalTargetOffsetY = 0.0f;
                    _goalTargetOffsetZ = -0.35f;
                    break;
            }
        }

        public void Update(int vehHandle, float stickX, float stickY, float zoomDelta, float dt)
        {
            if (!_active || _cam == 0 || !Natives.DOES_CAM_EXIST(_cam) || !Natives.DOES_VEHICLE_EXIST(vehHandle))
                return;

            if (dt <= 0f || dt > 0.25f)
                dt = 0.016f;

            // Mouse drag orbit (when enabled) + mouse wheel zoom
            float orbitX = stickX;
            float orbitY = stickY;
            float wheelZoom = zoomDelta;

            if (_cfg.AllowMouseOrbit)
            {
                if (Natives.IS_MOUSE_BUTTON_PRESSED(1) || Natives.IS_MOUSE_BUTTON_PRESSED(2))
                {
                    int mx = 0, my = 0;
                    Natives.GET_MOUSE_INPUT(out mx, out my);
                    orbitX += mx * 0.025f;
                    orbitY += my * 0.025f;
                }
                int wheel = 0;
                Natives.GET_MOUSE_WHEEL(out wheel);
                if (wheel != 0)
                {
                    wheelZoom -= wheel * 0.35f;
                }
            }

            if (Math.Abs(orbitX) > 0.001f)
                _goalYaw -= orbitX * 2.2f * _cfg.CameraSensitivity * dt;
            if (Math.Abs(orbitY) > 0.001f)
            {
                _goalPitch += orbitY * 1.3f * _cfg.CameraSensitivity * dt;
                if (_goalPitch < 0.03f) _goalPitch = 0.03f;
                if (_goalPitch > 0.95f) _goalPitch = 0.95f;
            }
            if (Math.Abs(wheelZoom) > 0.001f)
            {
                _goalDist += wheelZoom * 5.0f * _cfg.CameraZoomSpeed * dt;
                if (_goalDist < 3.0f) _goalDist = 3.0f;
                if (_goalDist > 9.0f) _goalDist = 9.0f;
            }

            float lerp = 1.0f - (float)Math.Exp(-7.5 * dt);
            _yaw += (_goalYaw - _yaw) * lerp;
            _pitch += (_goalPitch - _pitch) * lerp;
            _dist += (_goalDist - _dist) * lerp;
            _fov += (_goalFov - _fov) * lerp;
            _targetOffsetY += (_goalTargetOffsetY - _targetOffsetY) * lerp;
            _targetOffsetZ += (_goalTargetOffsetZ - _targetOffsetZ) * lerp;

            float tx, ty, tz;
            Natives.GET_OFFSET_FROM_CAR_IN_WORLD_COORDS(vehHandle, 0.25f, _targetOffsetY, _targetOffsetZ, out tx, out ty, out tz);

            float angle = _carBaseHeadingRad + _yaw;
            float horiz = (float)Math.Cos(_pitch) * _dist;
            float cx = tx + (float)Math.Sin(angle) * horiz;
            float cy = ty + (float)Math.Cos(angle) * horiz;
            float cz = tz + (float)Math.Sin(_pitch) * _dist;

            Natives.SET_CAM_POS(_cam, cx, cy, cz);
            Natives.POINT_CAM_AT_COORD(_cam, tx, ty, tz);
            Natives.SET_CAM_FOV(_cam, _fov);
        }

        public void Deactivate(int playerPed)
        {
            _active = false;
            if (_cam != 0)
            {
                try
                {
                    if (Natives.DOES_CAM_EXIST(_cam))
                    {
                        Natives.SET_CAM_ACTIVE(_cam, false);
                        Natives.SET_CAM_PROPAGATE(_cam, false);
                        Natives.DESTROY_CAM(_cam);
                    }
                }
                catch
                {
                }
                _cam = 0;
            }
            if (playerPed != 0 && Natives.DOES_CHAR_EXIST(playerPed))
            {
                try { Natives.SET_CAM_BEHIND_PED(playerPed); } catch { }
            }
        }
    }
}
