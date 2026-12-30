using System;
using System.Collections.Generic;

namespace LibertyCityCustomsPlus
{
    public struct CarColorEntry
    {
        public int Index;
        public string Name;
        public string Group;
        public byte R;
        public byte G;
        public byte B;

        public CarColorEntry(int index, string name, string group, byte r, byte g, byte b)
        {
            Index = index;
            Name = name;
            Group = group;
            R = r;
            G = g;
            B = b;
        }
    }

    public static class ColorCatalog
    {
        public static readonly string[] Groups = new string[]
        {
            "Todos",
            "Escuros / Cinza",
            "Brancos",
            "Vermelhos",
            "Azuis",
            "Verdes",
            "Amarelos / Laranja",
            "Marrons / Bege",
            "Roxos / Rosa"
        };

        public static readonly CarColorEntry[] All = new CarColorEntry[]
        {
            new CarColorEntry(0, "Black", "Escuros / Cinza", 10, 10, 12),
            new CarColorEntry(1, "Black Poly", "Escuros / Cinza", 22, 22, 26),
            new CarColorEntry(2, "Concord Blue Poly", "Azuis", 30, 48, 72),
            new CarColorEntry(3, "Pewter Gray Poly", "Escuros / Cinza", 68, 70, 74),
            new CarColorEntry(4, "Silver Stone Poly", "Escuros / Cinza", 122, 126, 132),
            new CarColorEntry(5, "Winning Silver Poly", "Escuros / Cinza", 150, 155, 160),
            new CarColorEntry(6, "Steel Gray Poly", "Escuros / Cinza", 88, 92, 98),
            new CarColorEntry(7, "Shadow Silver Poly", "Escuros / Cinza", 76, 82, 88),
            new CarColorEntry(8, "Silver Stone Poly 2", "Escuros / Cinza", 132, 136, 140),
            new CarColorEntry(9, "Porcelain Silver Poly", "Escuros / Cinza", 168, 170, 174),
            new CarColorEntry(10, "Gray Poly", "Escuros / Cinza", 100, 102, 106),
            new CarColorEntry(11, "Anthracite Gray Poly", "Escuros / Cinza", 52, 54, 58),
            new CarColorEntry(12, "Astra Silver Poly", "Escuros / Cinza", 142, 148, 154),
            new CarColorEntry(13, "Ascot Gray", "Escuros / Cinza", 112, 114, 118),
            new CarColorEntry(14, "Clear Crystal Blue Frost", "Azuis", 155, 176, 194),
            new CarColorEntry(15, "Silver Poly", "Escuros / Cinza", 162, 166, 170),
            new CarColorEntry(16, "Dark Titanium Poly", "Escuros / Cinza", 58, 60, 66),
            new CarColorEntry(17, "Titanium Frost Poly", "Escuros / Cinza", 128, 132, 138),
            new CarColorEntry(18, "Police White", "Brancos", 220, 224, 228),
            new CarColorEntry(19, "Medium Gray Poly", "Escuros / Cinza", 94, 96, 100),
            new CarColorEntry(20, "Medium Gray Poly 2", "Escuros / Cinza", 108, 110, 114),
            new CarColorEntry(21, "Steel Gray Poly 2", "Escuros / Cinza", 82, 86, 92),
            new CarColorEntry(22, "Slate Gray", "Escuros / Cinza", 64, 70, 76),
            new CarColorEntry(23, "Gun Metal Poly", "Escuros / Cinza", 46, 50, 56),
            new CarColorEntry(24, "Light Blue Grey", "Escuros / Cinza", 148, 160, 172),
            new CarColorEntry(25, "Securicor Light Gray", "Escuros / Cinza", 174, 176, 178),
            new CarColorEntry(26, "Arctic White", "Brancos", 232, 234, 236),
            new CarColorEntry(27, "Very Red", "Vermelhos", 190, 24, 24),
            new CarColorEntry(28, "Torino Red Pearl", "Vermelhos", 158, 22, 26),
            new CarColorEntry(29, "Formula Red", "Vermelhos", 206, 28, 24),
            new CarColorEntry(30, "Blaze Red", "Vermelhos", 184, 34, 28),
            new CarColorEntry(31, "Graceful Red Mica", "Vermelhos", 136, 24, 30),
            new CarColorEntry(32, "Garnet Red Poly", "Vermelhos", 118, 22, 28),
            new CarColorEntry(33, "Desert Red", "Vermelhos", 128, 36, 32),
            new CarColorEntry(34, "Cabernet Red Poly", "Vermelhos", 96, 18, 28),
            new CarColorEntry(35, "Turismo Red", "Vermelhos", 214, 32, 28),
            new CarColorEntry(36, "Desert Red 2", "Vermelhos", 140, 40, 34),
            new CarColorEntry(37, "Currant Red Solid", "Vermelhos", 124, 26, 30),
            new CarColorEntry(38, "Bright Currant Red Poly", "Vermelhos", 162, 30, 36),
            new CarColorEntry(39, "Electric Currant Red Poly", "Vermelhos", 176, 24, 38),
            new CarColorEntry(40, "Medium Cabernet Solid", "Vermelhos", 104, 20, 30),
            new CarColorEntry(41, "Wild Strawberry Poly", "Roxos / Rosa", 164, 36, 70),
            new CarColorEntry(42, "Medium Red Solid", "Vermelhos", 168, 34, 34),
            new CarColorEntry(43, "Bright Red", "Vermelhos", 218, 38, 34),
            new CarColorEntry(44, "Bright Crimson / Pink", "Roxos / Rosa", 210, 48, 86),
            new CarColorEntry(45, "Medium Garnet Red Poly", "Vermelhos", 122, 26, 32),
            new CarColorEntry(46, "Brilliant Red Poly", "Vermelhos", 198, 30, 30),
            new CarColorEntry(47, "Brilliant Red Poly 2", "Vermelhos", 204, 34, 34),
            new CarColorEntry(48, "Alabaster / Pink Beige", "Roxos / Rosa", 206, 186, 182),
            new CarColorEntry(49, "Twilight Blue Poly", "Azuis", 34, 52, 86),
            new CarColorEntry(50, "Dark Green", "Verdes", 24, 58, 34),
            new CarColorEntry(51, "Green", "Verdes", 36, 98, 48),
            new CarColorEntry(52, "Deep Jewel Green", "Verdes", 22, 74, 52),
            new CarColorEntry(53, "Agate Green", "Verdes", 40, 82, 56),
            new CarColorEntry(54, "Petrol Blue Green Poly", "Verdes", 26, 76, 80),
            new CarColorEntry(55, "Hoods Green", "Verdes", 34, 88, 52),
            new CarColorEntry(56, "Deep Green", "Verdes", 20, 62, 38),
            new CarColorEntry(57, "Dark Green Poly", "Verdes", 28, 70, 42),
            new CarColorEntry(58, "Forest Green", "Verdes", 32, 80, 44),
            new CarColorEntry(59, "Securicor Dark Green", "Verdes", 24, 54, 36),
            new CarColorEntry(60, "Seafoam Poly", "Verdes", 76, 134, 118),
            new CarColorEntry(61, "Pastel Alabaster Solid", "Brancos", 214, 212, 200),
            new CarColorEntry(62, "Midnight Blue", "Azuis", 18, 28, 58),
            new CarColorEntry(63, "Striking Blue", "Azuis", 28, 74, 152),
            new CarColorEntry(64, "Saxony Blue Poly", "Azuis", 44, 78, 126),
            new CarColorEntry(65, "Jasper Blue Green Poly", "Azuis", 40, 96, 110),
            new CarColorEntry(66, "Mariner Blue", "Azuis", 34, 88, 146),
            new CarColorEntry(67, "Harbor Blue Poly", "Azuis", 48, 86, 120),
            new CarColorEntry(68, "Diamond Blue Poly", "Azuis", 96, 144, 184),
            new CarColorEntry(69, "Surf Blue", "Azuis", 58, 126, 178),
            new CarColorEntry(70, "Nautical Blue Poly", "Azuis", 26, 60, 108),
            new CarColorEntry(71, "Light Crystal Blue Poly", "Azuis", 112, 156, 194),
            new CarColorEntry(72, "Medium Regatta Blue Poly", "Azuis", 38, 76, 134),
            new CarColorEntry(73, "Spinnaker Blue Solid", "Azuis", 42, 88, 162),
            new CarColorEntry(74, "Ultra Blue Poly", "Azuis", 28, 92, 206),
            new CarColorEntry(75, "Bright Blue Poly", "Azuis", 44, 118, 214),
            new CarColorEntry(76, "Nassau Blue Poly", "Azuis", 46, 98, 156),
            new CarColorEntry(77, "Medium Sapphire Blue", "Azuis", 30, 68, 128),
            new CarColorEntry(78, "Steel Blue Poly", "Azuis", 68, 96, 126),
            new CarColorEntry(79, "Light Sapphire Blue", "Azuis", 62, 108, 166),
            new CarColorEntry(80, "Malachite Poly", "Verdes", 36, 122, 92),
            new CarColorEntry(81, "Medium Maui Blue Poly", "Azuis", 52, 116, 168),
            new CarColorEntry(82, "Bright Blue Poly 2", "Azuis", 36, 128, 224),
            new CarColorEntry(83, "Bright Blue Poly 3", "Azuis", 48, 140, 230),
            new CarColorEntry(84, "Blue", "Azuis", 30, 86, 186),
            new CarColorEntry(85, "Dark Sapphire Blue Poly", "Azuis", 22, 48, 98),
            new CarColorEntry(86, "Light Sapphire Blue 2", "Azuis", 74, 122, 178),
            new CarColorEntry(87, "Medium Sapphire Firemist", "Azuis", 36, 78, 142),
            new CarColorEntry(88, "Twilight Blue Poly 2", "Azuis", 40, 60, 102),
            new CarColorEntry(89, "Taxi Yellow", "Amarelos / Laranja", 228, 178, 26),
            new CarColorEntry(90, "Race Yellow Solid", "Amarelos / Laranja", 240, 198, 24),
            new CarColorEntry(91, "Pastel Alabaster Yellow", "Amarelos / Laranja", 206, 196, 142),
            new CarColorEntry(92, "Oxford Yellow", "Amarelos / Laranja", 218, 184, 52),
            new CarColorEntry(93, "Flax", "Marrons / Bege", 184, 166, 122),
            new CarColorEntry(94, "Medium Flax", "Marrons / Bege", 164, 146, 106),
            new CarColorEntry(95, "Pueblo Beige", "Marrons / Bege", 188, 166, 134),
            new CarColorEntry(96, "Light Ivory", "Brancos", 224, 218, 198),
            new CarColorEntry(97, "Smoke Silver Poly", "Escuros / Cinza", 136, 134, 130),
            new CarColorEntry(98, "Bisque Frost Poly", "Marrons / Bege", 192, 178, 156),
            new CarColorEntry(99, "Burgundy / Dark Magenta", "Roxos / Rosa", 96, 24, 54),
            new CarColorEntry(100, "Vermilion Pink", "Roxos / Rosa", 218, 72, 108),
            new CarColorEntry(101, "Bright Vermilion Pink", "Roxos / Rosa", 232, 86, 126),
            new CarColorEntry(102, "Biston Brown Poly", "Marrons / Bege", 96, 68, 48),
            new CarColorEntry(103, "Light Beechwood Poly", "Marrons / Bege", 134, 102, 74),
            new CarColorEntry(104, "Dark Beechwood Poly", "Marrons / Bege", 78, 56, 38),
            new CarColorEntry(105, "Dark Sable Poly", "Marrons / Bege", 68, 52, 42),
            new CarColorEntry(106, "Medium Beechwood Poly", "Marrons / Bege", 112, 84, 60),
            new CarColorEntry(107, "Woodrose Poly", "Roxos / Rosa", 134, 86, 94),
            new CarColorEntry(108, "Sandalwood Frost Poly", "Marrons / Bege", 156, 128, 102),
            new CarColorEntry(109, "Medium Sandalwood Poly", "Marrons / Bege", 136, 108, 82),
            new CarColorEntry(110, "Copper Beige", "Marrons / Bege", 168, 118, 78),
            new CarColorEntry(111, "Warm Grey Mica", "Escuros / Cinza", 122, 116, 110),
            new CarColorEntry(112, "White", "Brancos", 242, 242, 244),
            new CarColorEntry(113, "Frost White", "Brancos", 228, 232, 236),
            new CarColorEntry(114, "Honey Beige Poly", "Marrons / Bege", 184, 152, 104),
            new CarColorEntry(115, "Seafoam Poly 2", "Verdes", 86, 148, 132),
            new CarColorEntry(116, "Light Titanium Poly", "Escuros / Cinza", 140, 144, 150),
            new CarColorEntry(117, "Light Champagne Poly", "Marrons / Bege", 198, 182, 148),
            new CarColorEntry(118, "Arctic Pearl Blue", "Azuis", 174, 198, 218),
            new CarColorEntry(119, "Light Driftwood Poly", "Marrons / Bege", 164, 144, 122),
            new CarColorEntry(120, "White Diamond Pearl", "Brancos", 236, 236, 240),
            new CarColorEntry(121, "Antelope Beige", "Marrons / Bege", 172, 148, 118),
            new CarColorEntry(122, "Currant Blue Poly", "Azuis", 42, 74, 124),
            new CarColorEntry(123, "Crystal Blue Poly", "Azuis", 82, 138, 188),
            new CarColorEntry(124, "Temple Curtain Purple", "Roxos / Rosa", 92, 46, 118),
            new CarColorEntry(125, "Cherry Red", "Vermelhos", 168, 22, 34),
            new CarColorEntry(126, "Securicor Dark Green 2", "Verdes", 26, 60, 40),
            new CarColorEntry(127, "Taxi Yellow 2", "Amarelos / Laranja", 234, 186, 28),
            new CarColorEntry(128, "Police Car Blue", "Azuis", 40, 82, 144),
            new CarColorEntry(129, "Mellow Burgundy", "Roxos / Rosa", 108, 30, 52),
            new CarColorEntry(130, "Desert Taupe Poly", "Marrons / Bege", 146, 124, 102),
            new CarColorEntry(131, "Lammy Orange", "Amarelos / Laranja", 238, 112, 22),
            new CarColorEntry(132, "Lammy Yellow", "Amarelos / Laranja", 244, 212, 30),
            new CarColorEntry(133, "Very White", "Brancos", 250, 250, 252)
        };

        public static List<CarColorEntry> GetByGroup(string group)
        {
            List<CarColorEntry> list = new List<CarColorEntry>();
            for (int i = 0; i < All.Length; i++)
            {
                if (group == "Todos" || All[i].Group == group)
                    list.Add(All[i]);
            }
            return list;
        }

        public static string GetNameByIndex(int idx)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Index == idx)
                    return All[i].Name;
            }
            return "Cor #" + idx;
        }
    }

    public struct NeonColorEntry
    {
        public string Name;
        public int R;
        public int G;
        public int B;

        public NeonColorEntry(string name, int r, int g, int b)
        {
            Name = name;
            R = r;
            G = g;
            B = b;
        }
    }

    public static class NeonCatalog
    {
        public static readonly NeonColorEntry[] Colors = new NeonColorEntry[]
        {
            new NeonColorEntry("Desligado", 0, 0, 0),
            new NeonColorEntry("Azul Eletrico", 0, 140, 255),
            new NeonColorEntry("Ciano", 0, 255, 235),
            new NeonColorEntry("Verde Neon", 40, 255, 70),
            new NeonColorEntry("Vermelho", 255, 28, 28),
            new NeonColorEntry("Laranja", 255, 115, 0),
            new NeonColorEntry("Amarelo", 255, 230, 20),
            new NeonColorEntry("Roxo", 165, 30, 255),
            new NeonColorEntry("Rosa Choque", 255, 35, 175),
            new NeonColorEntry("Branco Gelo", 235, 245, 255),
            new NeonColorEntry("Dourado", 255, 195, 55),
            new NeonColorEntry("Magenta", 220, 0, 220)
        };
    }
}
