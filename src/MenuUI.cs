using System;
using System.Collections.Generic;
using IVSDKDotNet.Native;

namespace LibertyCityCustomsPlus
{
    public class MenuItem
    {
        public string Label;
        public string Value;
        public bool Selected;
        public bool Installed;
        public bool Unavailable;
        public bool HasSwatch;
        public int SwatchR;
        public int SwatchG;
        public int SwatchB;

        public MenuItem(string label, string value)
        {
            Label = label;
            Value = value;
        }
    }

    public static class MenuUI
    {
        private const float PANEL_X = 0.175f;      // center X of main left panel
        private const float PANEL_W = 0.305f;      // width of main left panel
        private const float TOP_Y = 0.065f;        // top edge of header
        private const float HEADER_H = 0.068f;
        private const float SUBHDR_H = 0.028f;
        private const float ROW_H = 0.031f;
        private const int MAX_VISIBLE = 10;

        public static void DrawToast(string toastMessage, int toastR, int toastG, int toastB)
        {
            if (string.IsNullOrEmpty(toastMessage))
                return;

            float tx = 0.835f;
            float ty = 0.085f;
            float tw = 0.285f;
            float th = 0.040f;
            Natives.DRAW_RECT(tx, ty, tw, th, 10, 14, 22, 232);
            Natives.DRAW_RECT(tx, ty - th * 0.5f + 0.002f, tw, 0.004f, toastR, toastG, toastB, 255);
            DrawTextCentered(tx, ty - 0.010f, toastMessage, 0.19f, 0.28f, 248, 250, 252, 255, 0);
        }

        public static void DrawMechanicMenu(
            string phoneNumber,
            string subtitle,
            List<MenuItem> items,
            int selectedIndex,
            int playerMoney,
            string toastMessage,
            int toastR,
            int toastG,
            int toastB,
            bool usingController)
        {
            float left = PANEL_X - PANEL_W * 0.5f;
            float right = PANEL_X + PANEL_W * 0.5f;

            // Blue accent header for Mechanic / Personal Vehicles
            float hdrCenterY = TOP_Y + HEADER_H * 0.5f;
            Natives.DRAW_RECT(PANEL_X, hdrCenterY, PANEL_W, HEADER_H, 14, 20, 30, 242);
            Natives.DRAW_RECT(PANEL_X, TOP_Y + 0.0025f, PANEL_W, 0.005f, 65, 175, 255, 255);

            DrawTextLeft(left + 0.011f, TOP_Y + 0.012f, "MECANICO LCC", 0.29f, 0.44f, 255, 255, 255, 255, 0);
            DrawTextLeft(left + 0.011f, TOP_Y + 0.040f, "CEL: " + FormatPhone(phoneNumber), 0.195f, 0.28f, 105, 205, 255, 255, 0);
            DrawTextRight(left + 0.14f, right - 0.011f, TOP_Y + 0.040f, "$" + playerMoney.ToString("N0"), 0.20f, 0.29f, 115, 235, 130, 255, 0);

            float subTop = TOP_Y + HEADER_H;
            float subCenterY = subTop + SUBHDR_H * 0.5f;
            Natives.DRAW_RECT(PANEL_X, subCenterY, PANEL_W, SUBHDR_H, 8, 11, 16, 235);
            DrawTextLeft(left + 0.011f, subTop + 0.006f, subtitle.ToUpperInvariant(), 0.185f, 0.265f, 195, 208, 224, 255, 0);
            string counter = items.Count > 0 ? ((selectedIndex + 1) + " / " + items.Count) : "0 / 0";
            DrawTextRight(left + 0.18f, right - 0.011f, subTop + 0.006f, counter, 0.185f, 0.265f, 160, 175, 195, 255, 0);

            float listTop = subTop + SUBHDR_H;
            for (int i = 0; i < items.Count; i++)
            {
                MenuItem item = items[i];
                bool isSel = (i == selectedIndex);
                float rowCenterY = listTop + i * ROW_H + ROW_H * 0.5f;

                if (isSel)
                {
                    Natives.DRAW_RECT(PANEL_X, rowCenterY, PANEL_W, ROW_H, 238, 245, 252, 242);
                    Natives.DRAW_RECT(left + 0.002f, rowCenterY, 0.004f, ROW_H, 65, 175, 255, 255);
                }
                else
                {
                    int bgA = (i % 2 == 0) ? 205 : 220;
                    Natives.DRAW_RECT(PANEL_X, rowCenterY, PANEL_W, ROW_H, 12, 16, 24, bgA);
                }

                uint lr, lg, lb;
                if (isSel) { lr = 16; lg = 20; lb = 26; }
                else if (item.Unavailable) { lr = 120; lg = 128; lb = 140; }
                else { lr = 236; lg = 240; lb = 246; }

                DrawTextLeft(left + 0.011f, rowCenterY - 0.0095f, item.Label, 0.19f, 0.275f, lr, lg, lb, 255, 0);

                if (!string.IsNullOrEmpty(item.Value))
                {
                    uint vr, vg, vb;
                    if (isSel)
                    {
                        if (item.Installed) { vr = 20; vg = 120; vb = 45; }
                        else { vr = 30; vg = 40; vb = 54; }
                    }
                    else
                    {
                        if (item.Installed) { vr = 95; vg = 225; vb = 125; }
                        else if (item.Unavailable) { vr = 235; vg = 100; vb = 90; }
                        else { vr = 105; vg = 205; vb = 255; }
                    }
                    DrawTextRight(left + 0.13f, right - 0.011f, rowCenterY - 0.0095f, item.Value, 0.175f, 0.26f, vr, vg, vb, 255, 0);
                }
            }

            float hintY = 0.945f;
            float hintW = 0.48f;
            Natives.DRAW_RECT(0.50f, hintY, hintW, 0.032f, 8, 12, 18, 215);
            string hint = usingController
                ? "STICK/DPAD NAVEGAR   |   A CONFIRMAR   |   B FECHAR"
                : "W/S ou SETAS NAVEGAR   |   E/ENTER CONFIRMAR   |   Q/BACKSPACE FECHAR";
            DrawTextCentered(0.50f, hintY - 0.009f, hint, 0.18f, 0.26f, 225, 232, 242, 255, 0);

            DrawToast(toastMessage, toastR, toastG, toastB);
        }

        public static void DrawEntrancePrompt(string message)
        {
            float cx = 0.50f;
            float cy = 0.875f;
            float w = 0.36f;
            float h = 0.042f;
            Natives.DRAW_RECT(cx, cy, w, h, 8, 12, 18, 215);
            Natives.DRAW_RECT(cx, cy - h * 0.5f + 0.002f, w, 0.003f, 255, 165, 30, 240);
            DrawTextCentered(cx, cy - 0.011f, message, 0.24f, 0.36f, 245, 248, 252, 255, 0);
        }

        public static void DrawMenu(
            string title,
            string subtitle,
            List<MenuItem> items,
            int selectedIndex,
            int playerMoney,
            string vehicleName,
            VehicleStats currentStats,
            VehicleStats previewStats,
            bool showPreviewDelta,
            string toastMessage,
            int toastR,
            int toastG,
            int toastB,
            bool usingController)
        {
            float left = PANEL_X - PANEL_W * 0.5f;
            float right = PANEL_X + PANEL_W * 0.5f;

            // Header background + accent bar
            float hdrCenterY = TOP_Y + HEADER_H * 0.5f;
            Natives.DRAW_RECT(PANEL_X, hdrCenterY, PANEL_W, HEADER_H, 16, 20, 28, 242);
            Natives.DRAW_RECT(PANEL_X, TOP_Y + 0.0025f, PANEL_W, 0.005f, 255, 165, 30, 255);

            // Title & Vehicle tag
            DrawTextLeft(left + 0.011f, TOP_Y + 0.012f, "LIBERTY CITY CUSTOMS+", 0.29f, 0.44f, 255, 255, 255, 255, 0);
            DrawTextLeft(left + 0.011f, TOP_Y + 0.040f, vehicleName.ToUpperInvariant(), 0.20f, 0.29f, 255, 185, 65, 255, 0);
            DrawTextRight(left + 0.14f, right - 0.011f, TOP_Y + 0.040f, "$" + playerMoney.ToString("N0"), 0.20f, 0.29f, 115, 235, 130, 255, 0);

            // Subheader (section + item counter)
            float subTop = TOP_Y + HEADER_H;
            float subCenterY = subTop + SUBHDR_H * 0.5f;
            Natives.DRAW_RECT(PANEL_X, subCenterY, PANEL_W, SUBHDR_H, 8, 11, 16, 235);
            DrawTextLeft(left + 0.011f, subTop + 0.006f, subtitle.ToUpperInvariant(), 0.185f, 0.265f, 195, 208, 224, 255, 0);
            string counter = items.Count > 0 ? ((selectedIndex + 1) + " / " + items.Count) : "0 / 0";
            DrawTextRight(left + 0.18f, right - 0.011f, subTop + 0.006f, counter, 0.185f, 0.265f, 160, 175, 195, 255, 0);

            // Visible window
            int count = items.Count;
            int visible = count < MAX_VISIBLE ? count : MAX_VISIBLE;
            int start = 0;
            if (count > MAX_VISIBLE)
            {
                start = selectedIndex - MAX_VISIBLE / 2;
                if (start < 0) start = 0;
                if (start > count - MAX_VISIBLE) start = count - MAX_VISIBLE;
            }

            float listTop = subTop + SUBHDR_H;
            for (int i = 0; i < visible; i++)
            {
                int idx = start + i;
                MenuItem item = items[idx];
                bool isSel = (idx == selectedIndex);
                float rowCenterY = listTop + i * ROW_H + ROW_H * 0.5f;

                if (isSel)
                {
                    Natives.DRAW_RECT(PANEL_X, rowCenterY, PANEL_W, ROW_H, 240, 244, 250, 242);
                    Natives.DRAW_RECT(left + 0.002f, rowCenterY, 0.004f, ROW_H, 255, 165, 30, 255);
                }
                else
                {
                    int bgA = (i % 2 == 0) ? 205 : 220;
                    Natives.DRAW_RECT(PANEL_X, rowCenterY, PANEL_W, ROW_H, 12, 16, 24, bgA);
                }

                float textX = left + 0.011f;
                if (item.HasSwatch)
                {
                    float swX = left + 0.016f;
                    Natives.DRAW_RECT(swX, rowCenterY, 0.011f, 0.017f, 0, 0, 0, 220);
                    Natives.DRAW_RECT(swX, rowCenterY, 0.009f, 0.014f, item.SwatchR, item.SwatchG, item.SwatchB, 255);
                    textX = left + 0.027f;
                }

                uint lr, lg, lb;
                if (isSel) { lr = 16; lg = 20; lb = 26; }
                else if (item.Unavailable) { lr = 120; lg = 128; lb = 140; }
                else { lr = 236; lg = 240; lb = 246; }

                DrawTextLeft(textX, rowCenterY - 0.0095f, item.Label, 0.195f, 0.285f, lr, lg, lb, 255, 0);

                if (!string.IsNullOrEmpty(item.Value))
                {
                    uint vr, vg, vb;
                    if (isSel)
                    {
                        if (item.Installed) { vr = 20; vg = 125; vb = 45; }
                        else { vr = 30; vg = 38; vb = 48; }
                    }
                    else
                    {
                        if (item.Installed) { vr = 95; vg = 225; vb = 125; }
                        else if (item.Unavailable) { vr = 125; vg = 125; vb = 135; }
                        else { vr = 255; vg = 195; vb = 85; }
                    }
                    DrawTextRight(left + 0.125f, right - 0.011f, rowCenterY - 0.0095f, item.Value, 0.175f, 0.265f, vr, vg, vb, 255, 0);
                }
            }

            // Scroll indicator footer
            float afterListY = listTop + visible * ROW_H;
            if (count > MAX_VISIBLE)
            {
                Natives.DRAW_RECT(PANEL_X, afterListY + 0.011f, PANEL_W, 0.022f, 8, 11, 16, 232);
                string arrows = (start > 0 ? "^ " : "  ") + "ROLAGEM" + (start + MAX_VISIBLE < count ? " v" : "  ");
                DrawTextCentered(PANEL_X, afterListY + 0.003f, arrows, 0.18f, 0.24f, 175, 190, 210, 255, 0);
                afterListY += 0.022f;
            }

            // Stats Card right below the menu
            DrawStatsCard(PANEL_X, afterListY + 0.010f, PANEL_W, currentStats, previewStats, showPreviewDelta);

            // Bottom control hint bar
            float hintY = 0.945f;
            float hintW = 0.56f;
            Natives.DRAW_RECT(0.50f, hintY, hintW, 0.032f, 8, 12, 18, 215);
            string hint = usingController
                ? "STICK/DPAD NAVEGAR   |   A CONFIRMAR   |   B VOLTAR   |   R-STICK CAM   |   L3 NITRO   |   R3 NEON"
                : "W/S NAVEGAR   |   A/D FILTRO   |   E CONFIRMAR   |   Q/BACKSPACE VOLTAR   |   SHIFT NITRO   |   N NEON";
            DrawTextCentered(0.50f, hintY - 0.009f, hint, 0.18f, 0.26f, 225, 232, 242, 255, 0);

            // Toast notification banner (top right)
            if (!string.IsNullOrEmpty(toastMessage))
            {
                float tx = 0.845f;
                float ty = 0.085f;
                float tw = 0.255f;
                float th = 0.038f;
                Natives.DRAW_RECT(tx, ty, tw, th, 10, 14, 22, 230);
                Natives.DRAW_RECT(tx, ty - th * 0.5f + 0.002f, tw, 0.004f, toastR, toastG, toastB, 255);
                DrawTextCentered(tx, ty - 0.010f, toastMessage, 0.21f, 0.30f, 248, 250, 252, 255, 0);
            }
        }

        private static void DrawStatsCard(float cx, float topY, float w, VehicleStats cur, VehicleStats prev, bool showDelta)
        {
            float cardH = 0.145f;
            float left = cx - w * 0.5f;
            Natives.DRAW_RECT(cx, topY + cardH * 0.5f, w, cardH, 10, 14, 22, 225);
            Natives.DRAW_RECT(cx, topY + 0.0015f, w, 0.003f, 80, 165, 255, 220);

            DrawTextLeft(left + 0.011f, topY + 0.006f, "DESEMPENHO", 0.18f, 0.25f, 155, 195, 245, 255, 0);

            float rowY = topY + 0.031f;
            float step = 0.022f;
            DrawStatBar(left + 0.011f, rowY, w - 0.022f, "VEL. MAX", cur.Speed, prev.Speed, showDelta);
            DrawStatBar(left + 0.011f, rowY + step, w - 0.022f, "ACELERACAO", cur.Acceleration, prev.Acceleration, showDelta);
            DrawStatBar(left + 0.011f, rowY + step * 2f, w - 0.022f, "FREIOS", cur.Braking, prev.Braking, showDelta);
            DrawStatBar(left + 0.011f, rowY + step * 3f, w - 0.022f, "TRACAO", cur.Traction, prev.Traction, showDelta);
            DrawStatBar(left + 0.011f, rowY + step * 4f, w - 0.022f, "SUSPENSAO", cur.Suspension, prev.Suspension, showDelta);
        }

        private static void DrawStatBar(float leftX, float y, float totalW, string label, float curVal, float prevVal, bool showDelta)
        {
            DrawTextLeft(leftX, y - 0.007f, label, 0.165f, 0.23f, 215, 224, 236, 255, 0);

            float barX = leftX + 0.082f;
            float barW = totalW - 0.082f;
            float barH = 0.0085f;
            float barCenterX = barX + barW * 0.5f;

            // Track
            Natives.DRAW_RECT(barCenterX, y + 0.001f, barW, barH, 36, 44, 58, 220);

            float baseFill = Clamp01(curVal);
            float previewFill = Clamp01(prevVal);

            if (showDelta && previewFill > baseFill + 0.003f)
            {
                // Green upgrade preview segment
                float dw = barW * previewFill;
                Natives.DRAW_RECT(barX + dw * 0.5f, y + 0.001f, dw, barH, 72, 225, 115, 240);
                // Current white fill on top
                float cw = barW * baseFill;
                Natives.DRAW_RECT(barX + cw * 0.5f, y + 0.001f, cw, barH, 235, 242, 250, 250);
            }
            else if (showDelta && previewFill < baseFill - 0.003f)
            {
                // Red downgrade segment
                float cw = barW * baseFill;
                Natives.DRAW_RECT(barX + cw * 0.5f, y + 0.001f, cw, barH, 235, 78, 72, 235);
                float dw = barW * previewFill;
                Natives.DRAW_RECT(barX + dw * 0.5f, y + 0.001f, dw, barH, 235, 242, 250, 250);
            }
            else
            {
                float cw = barW * baseFill;
                Natives.DRAW_RECT(barX + cw * 0.5f, y + 0.001f, cw, barH, 235, 242, 250, 245);
            }
        }

        private static string FormatPhone(string number)
        {
            if (string.IsNullOrEmpty(number)) return "";
            if (number.Length == 10)
                return number.Substring(0, 3) + "-" + number.Substring(3, 3) + "-" + number.Substring(6, 4);
            if (number.Length == 7)
                return number.Substring(0, 3) + "-" + number.Substring(3, 4);
            return number;
        }

        private static float Clamp01(float v)
        {
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }

        private static void DrawTextLeft(float x, float y, string text, float sx, float sy, uint r, uint g, uint b, uint a, uint font)
        {
            Natives.SET_TEXT_FONT(font);
            Natives.SET_TEXT_SCALE(sx, sy);
            Natives.SET_TEXT_COLOUR(r, g, b, a);
            Natives.SET_TEXT_PROPORTIONAL(true);
            Natives.SET_TEXT_CENTRE(false);
            Natives.SET_TEXT_RIGHT_JUSTIFY(false);
            Natives.SET_TEXT_WRAP(0.0f, 1.0f);
            Natives.SET_TEXT_DROPSHADOW(true, 0, 0, 0, 200);
            Natives.DISPLAY_TEXT_WITH_LITERAL_STRING(x, y, "STRING", text ?? "");
        }

        private static void DrawTextCentered(float cx, float y, string text, float sx, float sy, uint r, uint g, uint b, uint a, uint font)
        {
            Natives.SET_TEXT_FONT(font);
            Natives.SET_TEXT_SCALE(sx, sy);
            Natives.SET_TEXT_COLOUR(r, g, b, a);
            Natives.SET_TEXT_PROPORTIONAL(true);
            Natives.SET_TEXT_CENTRE(true);
            Natives.SET_TEXT_RIGHT_JUSTIFY(false);
            Natives.SET_TEXT_WRAP(0.0f, 1.0f);
            Natives.SET_TEXT_DROPSHADOW(true, 0, 0, 0, 200);
            Natives.DISPLAY_TEXT_WITH_LITERAL_STRING(cx, y, "STRING", text ?? "");
        }

        private static void DrawTextRight(float wrapLeft, float rightX, float y, string text, float sx, float sy, uint r, uint g, uint b, uint a, uint font)
        {
            Natives.SET_TEXT_FONT(font);
            Natives.SET_TEXT_SCALE(sx, sy);
            Natives.SET_TEXT_COLOUR(r, g, b, a);
            Natives.SET_TEXT_PROPORTIONAL(true);
            Natives.SET_TEXT_CENTRE(false);
            Natives.SET_TEXT_RIGHT_JUSTIFY(true);
            // In GTA IV natives, DISPLAY_TEXT x sets the left bound of the line width when right-justified!
            Natives.SET_TEXT_WRAP(wrapLeft, rightX);
            Natives.SET_TEXT_DROPSHADOW(true, 0, 0, 0, 200);
            Natives.DISPLAY_TEXT_WITH_LITERAL_STRING(0.0f, y, "STRING", text ?? "");
        }
    }
}
