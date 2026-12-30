using System;
using IVSDKDotNet.Native;

namespace LibertyCityCustomsPlus
{
    public static class NeonSystem
    {
        public static void RenderVehicleNeon(int vehHandle, int colorIndex, bool enabled)
        {
            if (!enabled || colorIndex <= 0 || colorIndex >= NeonCatalog.Colors.Length)
                return;

            if (vehHandle == 0 || !Natives.DOES_VEHICLE_EXIST(vehHandle) || Natives.IS_CAR_DEAD(vehHandle))
                return;

            NeonColorEntry c = NeonCatalog.Colors[colorIndex];
            float wx, wy, wz;

            // Three evenly-spaced dynamic lights beneath the chassis for smooth underglow coverage
            Natives.GET_OFFSET_FROM_CAR_IN_WORLD_COORDS(vehHandle, 0.0f, 1.15f, -0.55f, out wx, out wy, out wz);
            Natives.DRAW_LIGHT_WITH_RANGE(wx, wy, wz, c.R, c.G, c.B, 3.0f, 8.5f);

            Natives.GET_OFFSET_FROM_CAR_IN_WORLD_COORDS(vehHandle, 0.0f, 0.0f, -0.55f, out wx, out wy, out wz);
            Natives.DRAW_LIGHT_WITH_RANGE(wx, wy, wz, c.R, c.G, c.B, 3.4f, 10.0f);

            Natives.GET_OFFSET_FROM_CAR_IN_WORLD_COORDS(vehHandle, 0.0f, -1.15f, -0.55f, out wx, out wy, out wz);
            Natives.DRAW_LIGHT_WITH_RANGE(wx, wy, wz, c.R, c.G, c.B, 3.0f, 8.5f);
        }
    }
}
