using System.Collections.Generic;
using System.Collections.Frozen;

namespace BatteryBar.Providers;

// Protocol sources and exclusions are tracked in docs/receivers.md.
// Rongyuan USB identifiers from qu1ncky/BatteryTray (see docs/BatteryTray-LICENSE.txt).
internal enum Family
{
    Rongyuan, Sonix, SonixInfo, Asus, AsusSteps, AsusKeyboard, Incott, Split,
    Glorious, Vgn, Keychron, Link, Mchose, Jabra, Jbl, Bragi, DriverCore, Quantum, Nari,
    R5Ultra, ViaDongle
}

internal sealed record Profile(Family Protocol, string Name, int Interface = -1, bool Cable = false)
{
    internal static readonly FrozenDictionary<uint, Profile> Catalog = Build();

    private static FrozenDictionary<uint, Profile> Build()
    {
        var entries = new Dictionary<uint, Profile>();
        void Register(Profile profile, params uint[] ids)
        {
            foreach (uint id in ids) entries.Add(id, profile);
        }
        Register(new(Family.Rongyuan, "Rongyuan", 2),
            0x0DB0_197E, 0x0DB0_8E9A, 0x145F_0376, 0x145F_038D, 0x14A5_C045, 0x25AA_2008,
            0x25AA_4008, 0x25AA_4018, 0x3151_4014, 0x3151_4017, 0x3151_4021, 0x3151_4027,
            0x3151_402D, 0x3151_4038, 0x3151_5006, 0x3151_5008, 0x3151_5026, 0x3151_502B,
            0x3151_5031, 0x3151_503D, 0x3151_5042, 0x3151_5045, 0x3151_504E, 0x3151_5050,
            0x3151_5052, 0x3151_5055, 0x3151_505A, 0x342D_E3E0, 0x342D_E3E1, 0x342D_E3E2,
            0x342D_E3E6, 0x342D_E3E7, 0x342D_E3E8, 0x342D_E3F5, 0x342D_E3F6, 0x342D_E3F7,
            0x342D_E3FB, 0x342D_E3FC, 0x342D_E3FD, 0x347A_A302, 0x347A_A305, 0x374A_A205,
            0x374A_A217, 0x374A_A220, 0x374A_A223, 0x374A_A226, 0x374A_A229, 0x374A_A234,
            0x374A_A237, 0x374A_A251, 0x374A_A263, 0x374A_A268, 0x374A_A311, 0x374A_A314,
            0x374A_A319, 0x374A_A322, 0x374A_A329, 0x374A_A355, 0x379A_1804, 0x379A_1807,
            0x38A9_0002, 0x391D_1A04, 0x391D_1A08, 0x391D_1A0E, 0x391D_1A13, 0x391D_1A25,
            0x391D_1A2B, 0x391D_1A34, 0x391D_2017, 0x391D_2A05, 0x39AB_7000, 0x39AB_7003,
            0x39AB_7006, 0x39AB_7007, 0x39AB_7008, 0x39AB_7009);

        Register(new(Family.Sonix, "SONiX", 3), 0x05AC_024F, 0x0C45_FEFE, 0x0C45_FDFD);
        Register(new(Family.Sonix, "EPOMAKER Galaxy100", 2), 0x342D_E489);
        Register(new(Family.Sonix, "SONiX"),
            0x342D_E479, 0x342D_E485, 0x342D_E4BC, 0x342D_E4C2, 0x342D_E407, 0x388D_0003,
            0x0DB0_0CA0, 0x36B0_30BD, 0x342D_E51A, 0x342D_E487, 0x342D_E537, 0x19F5_3245,
            0x362D_D028, 0x362D_D030, 0x362D_D101, 0x342D_E49F, 0x0DB0_8A8F, 0x373B_111F,
            0x55D4_0664, 0xFFFE_003D, 0xFFFE_0047, 0x373B_1053, 0x6D66_8888, 0x373B_1151,
            0x373B_1193, 0x373B_11FF, 0x6D66_8572, 0x36B0_3122, 0x342D_E4C5, 0x342D_E471,
            0x19F5_32F5, 0x36B0_3035, 0x36B0_3005, 0x342D_EA80, 0x36B0_2003);

        Register(new(Family.SonixInfo, "SONiX", 3),
            0x0C45_FEF9, 0x0C45_FEFA, 0x0C45_FEFD, 0x0C45_8012);

        Register(new(Family.Asus, "ASUS Gladius III Aimpoint", 0), 0x0B05_1A72);
        Register(new(Family.Asus, "ASUS Gladius III Aimpoint", 0, Cable: true), 0x0B05_1A70);
        Register(new(Family.Asus, "ASUS Gladius III EVA 2", 0), 0x0B05_1B0C);
        Register(new(Family.Asus, "ASUS Gladius III EVA 2", 0, Cable: true), 0x0B05_1B0A);
        Register(new(Family.Asus, "ASUS Gladius III Wireless", 0), 0x0B05_197F);
        Register(new(Family.Asus, "ASUS Gladius III Wireless", 0, Cable: true), 0x0B05_197D);
        Register(new(Family.Asus, "ASUS Chakram X", 0), 0x0B05_1A1A);
        Register(new(Family.Asus, "ASUS Chakram X", 0, Cable: true), 0x0B05_1A18);
        Register(new(Family.Asus, "ASUS Harpe Ace Aim Lab", 0), 0x0B05_1A94);
        Register(new(Family.Asus, "ASUS Harpe Ace Aim Lab", 0, Cable: true), 0x0B05_1A92);
        Register(new(Family.Asus, "ASUS Keris Wireless Aimpoint", 0), 0x0B05_1A68);
        Register(new(Family.Asus, "ASUS Keris Wireless Aimpoint", 0, Cable: true), 0x0B05_1A66);
        Register(new(Family.Asus, "ASUS Spatha X", 0), 0x0B05_1979);
        Register(new(Family.Asus, "ASUS Spatha X", 0, Cable: true), 0x0B05_1977);
        Register(new(Family.Asus, "ASUS TUF M4 Wireless", 0), 0x0B05_19F4);
        Register(new(Family.Asus, "ASUS TX Gaming Mouse", 0), 0x0B05_1A8D);
        Register(new(Family.Asus, "ASUS TX Gaming Mouse Mini", 0), 0x0B05_1AF5);
        Register(new(Family.Asus, "ASUS TX Gaming Mouse Mini", 0, Cable: true), 0x0B05_1AF3);
        Register(new(Family.Asus, "ASUS TUF Mini Miku", 0), 0x0B05_1C57);
        Register(new(Family.Asus, "ASUS TUF Mini Miku", 0, Cable: true), 0x0B05_1C56);
        Register(new(Family.Asus, "ASUS Harpe II Ace", 0, Cable: true), 0x0B05_1C69);
        Register(new(Family.Asus, "ASUS Harpe Ace Extreme", 0, Cable: true), 0x0B05_1B67);
        Register(new(Family.Asus, "ASUS Harpe Ace Mini", 0, Cable: true), 0x0B05_1B63);
        Register(new(Family.Asus, "ASUS Keris II Ace", 0, Cable: true), 0x0B05_1B16);
        Register(new(Family.Asus, "ASUS Keris II Origin", 0, Cable: true), 0x0B05_1C0C);
        Register(new(Family.Asus, "ASUS Keris II Origin KJP", 0, Cable: true), 0x0B05_1D4C);

        Register(new(Family.AsusSteps, "ASUS Chakram", 0), 0x0B05_18E5);
        Register(new(Family.AsusSteps, "ASUS Chakram", 0, Cable: true), 0x0B05_18E3);
        Register(new(Family.AsusSteps, "ASUS Keris Wireless", 0), 0x0B05_1960);
        Register(new(Family.AsusSteps, "ASUS Keris Wireless", 0, Cable: true), 0x0B05_195E);
        Register(new(Family.AsusSteps, "ASUS Keris EVA", 0), 0x0B05_1A59);
        Register(new(Family.AsusSteps, "ASUS Keris EVA", 0, Cable: true), 0x0B05_1A57);
        Register(new(Family.AsusSteps, "ASUS Pugio II", 0), 0x0B05_1908);
        Register(new(Family.AsusSteps, "ASUS Pugio II", 0, Cable: true), 0x0B05_1906);
        Register(new(Family.AsusSteps, "ASUS Strix Impact II Wireless", 0), 0x0B05_1949);
        Register(new(Family.AsusSteps, "ASUS Strix Impact II Wireless", 0, Cable: true), 0x0B05_1947);

        Register(new(Family.AsusKeyboard, "ROG Strix Scope RX TKL", 1), 0x0B05_1A07);

        Register(new(Family.Incott, "Incott", 3), 0x093A_522C);

        Register(new(Family.Split, "CompX", 1), 0x25A7_FA7C);
        Register(new(Family.Split, "CompX", 1, Cable: true), 0x25A7_FA7B);
        Register(new(Family.Split, "DAREU EM901X", 1), 0x260D_1074);
        Register(new(Family.Split, "DAREU EM901X", 1, Cable: true), 0x260D_1090);
        Register(new(Family.Split, "Sharkoon SGM50W", 1), 0x260D_1125);
        Register(new(Family.Split, "iRocks M31R"), 0x14A5_C009);

        Register(new(Family.Glorious, "Glorious Model O"), 0x258A_2022);
        Register(new(Family.Glorious, "Glorious Model D"), 0x258A_2023);
        Register(new(Family.Glorious, "Glorious Model O-"), 0x258A_2024);
        Register(new(Family.Glorious, "Glorious Model D-"), 0x258A_2025);

        Register(new(Family.Vgn, "VGN Dragonfly"),
            0x391D_1A20, 0x391D_1A21, 0x391D_1A22, 0x391D_1A23, 0x391D_1A35, 0x391D_1A36,
            0x391D_1A3B, 0x391D_1A3C, 0x391D_1A3E);

        Register(new(Family.Keychron, "Keychron"), 0x3434_D028, 0x3434_D029, 0x3434_D05A);
        Register(new(Family.Keychron, "Keychron M5", Cable: true), 0x3434_D048);
        Register(new(Family.Keychron, "Keychron BM25", Cable: true), 0x3434_D062);
        Register(new(Family.Keychron, "Keychron G6 HE 8K", Cable: true), 0x3434_D09D);
        Register(new(Family.Keychron, "JZ M5"), 0x362D_D107, 0x362D_D108);

        Register(new(Family.Link, "Keychron Link"), 0x3434_D030, 0x3434_D031);

        Register(new(Family.Mchose, "MCHOSE"),
            0x3837_1001, 0x3837_100A, 0x3837_100B, 0x3837_100C, 0x3837_1012, 0x5253_1020,
            0x41E4_1102);
        Register(new(Family.Mchose, "MCHOSE A5 V2 Ultra", Cable: true), 0x41E4_1101);

        Register(new(Family.Jabra, "Jabra Link 390", 3),
            0x0B0E_2E50, 0x0B0E_2E51, 0x0B0E_2E56, 0x0B0E_2E57);

        Register(new(Family.Jbl, "JBL Quantum 910", 5), 0x0ECB_2088);
        Register(new(Family.Jbl, "JBL Quantum 350", 3), 0x0ECB_206B);
        Register(new(Family.Jbl, "JBL Quantum 610", 5), 0x0ECB_205C);
        Register(new(Family.Jbl, "JBL Quantum 360", 5), 0x0ECB_2115);
        Register(new(Family.Jbl, "JBL Quantum 810", 5), 0x0ECB_2069);

        Register(new(Family.Bragi, "Corsair"),
            0x1B1C_0A64, 0x1B1C_0A62, 0x1B1C_0A3E, 0x1B1C_0A3D, 0x1B1C_0A97, 0x1B1C_2A08,
            0x1B1C_0A6B, 0x1B1C_0A42);

        Register(new(Family.Glorious, "Glorious Model O", Cable: true), 0x258A_2011);
        Register(new(Family.Glorious, "Glorious Model D", Cable: true), 0x258A_2012);
        Register(new(Family.Glorious, "Glorious Model O-", Cable: true), 0x258A_2013);
        Register(new(Family.Glorious, "Glorious Model D-", Cable: true), 0x258A_2014);
        Register(new(Family.Glorious, "Glorious Model D 2 PRO", Cable: true), 0x258A_201A);
        Register(new(Family.Glorious, "Glorious Model O PRO"), 0x258A_2027);
        Register(new(Family.Glorious, "Glorious Model O 2"), 0x258A_2033);
        Register(new(Family.Glorious, "Glorious Model D 2 PRO"), 0x258A_2034, 0x258A_2036);
        Register(new(Family.Glorious, "Glorious Series One PRO"), 0x258A_2031);
        Register(new(Family.Glorious, "Glorious Series One PRO", Cable: true), 0x258A_2018);
        Register(new(Family.DriverCore, "LAMZU"),
            0x37B0_0003, 0x37B0_000B, 0x37B0_000D, 0x37B0_000E, 0x37B0_000F, 0x37B0_0010,
            0x37B0_0013, 0x37B0_0015, 0x37B0_0019, 0x37B0_001B, 0x37B0_001E, 0x37B0_0023,
            0x37B0_0027, 0x37B0_002A, 0x37B0_002B, 0x37B0_002E, 0x37B0_0032, 0x37B0_003B,
            0x37B0_003F, 0x37B0_0048, 0x37B0_0050, 0x37B0_0052, 0x37B0_0054);
        Register(new(Family.DriverCore, "LAMZU", Cable: true),
            0x37B0_0005, 0x37B0_0007, 0x37B0_0009, 0x37B0_0011, 0x37B0_0017, 0x37B0_001C,
            0x37B0_001F, 0x37B0_0021, 0x37B0_0025, 0x37B0_0028, 0x37B0_002C, 0x37B0_0030,
            0x37B0_003A, 0x37B0_003C, 0x37B0_003E, 0x37B0_0040, 0x37B0_0042, 0x37B0_0044,
            0x37B0_0046, 0x37B0_0056);
        Register(new(Family.DriverCore, "DriverCore"), 0x373E_0022);
        Register(new(Family.R5Ultra, "Attack Shark R5 Ultra"), 0x373E_0047);
        Register(new(Family.R5Ultra, "Attack Shark R5 Ultra", Cable: true), 0x373E_0046);
        Register(new(Family.ViaDongle, "VIA 2.4G", 1), 0x36B0_3002);
        Register(new(Family.DriverCore, "WLMOUSE"),
            0x36A7_A885, 0x36A7_A868, 0x36A7_A880, 0x36A7_A856, 0x36A7_A860, 0x36A7_A870,
            0x36A7_A878, 0x36A7_A883);
        Register(new(Family.DriverCore, "Hitscan Hyperlight"), 0x3770_0300);
        Register(new(Family.DriverCore, "Hitscan Hyperlight", Cable: true), 0x3770_0136, 0x3770_0194);
        Register(new(Family.Quantum, "JBL Quantum 520"), 0x0ECB_218D);
        Register(new(Family.Quantum, "JBL Quantum 520", Cable: true), 0x0ECB_218E);
        Register(new(Family.Quantum, "JBL Quantum 520X"), 0x0ECB_21A7);
        Register(new(Family.Quantum, "JBL Quantum 520X", Cable: true), 0x0ECB_21A9);
        Register(new(Family.Quantum, "JBL Quantum 650"), 0x0ECB_2125);
        Register(new(Family.Quantum, "JBL Quantum 650", Cable: true), 0x0ECB_2126);
        Register(new(Family.Quantum, "JBL Quantum 650X"), 0x0ECB_213B);
        Register(new(Family.Quantum, "JBL Quantum 650X", Cable: true), 0x0ECB_213D);
        Register(new(Family.Quantum, "JBL Quantum 850"), 0x0ECB_219A);
        Register(new(Family.Quantum, "JBL Quantum 850", Cable: true), 0x0ECB_219B);
        Register(new(Family.Quantum, "JBL Quantum 950"), 0x0ECB_2127);
        Register(new(Family.Quantum, "JBL Quantum 950", Cable: true), 0x0ECB_2128);
        Register(new(Family.Quantum, "JBL Quantum 950X"), 0x0ECB_213E);
        Register(new(Family.Quantum, "JBL Quantum 950X", Cable: true), 0x0ECB_2140);
        Register(new(Family.Nari, "Razer Nari"), 0x1532_051C);
        Register(new(Family.Nari, "Razer Nari Essential"), 0x1532_051E);
        Register(new(Family.Nari, "Razer Barracuda X (2021)"), 0x1532_0536);
        Register(new(Family.Nari, "Razer BlackShark V2 Pro"), 0x1532_0528);
        return entries.ToFrozenDictionary();
    }

    internal bool Accepts(int mi, uint usage, int input, int output, int feature)
    {
        if (Interface >= 0 && mi != Interface) return false;
        int page = (int)(usage >> 16);
        bool duplex = input == output;
        return Protocol switch
        {
            Family.Rongyuan => usage == 0xFFFF0002 && feature == 65,
            Family.Sonix => usage == 0xFF600061 && duplex && input == 33,
            Family.SonixInfo => usage == 0xFF600061 && duplex && input is 33 or 65,
            Family.Asus or Family.AsusSteps => page >= 0xFF00 && duplex && input == 65,
            Family.AsusKeyboard => usage == 0xFF000001 && duplex && input == 65,
            Family.Incott => usage == 0xFF050001 && input == 33,
            Family.Split => usage == 0xFF020002 && feature == 17,
            Family.Glorious => page is 0xFFA0 or 0xFFFF && feature == 65,
            Family.Vgn or Family.Keychron => usage == 0xFFC10001 && duplex && input == 64,
            Family.Link => page == 0x008C && feature is >= 16 and <= 65,
            Family.Mchose => usage == 0xFF010001 && feature == 65,
            Family.Jabra => usage == 0xFF000005 && duplex && input == 64,
            Family.Jbl => feature is >= 2 and <= 512,
            Family.Bragi => page == 0xFF42 && duplex && input == 64,
            Family.DriverCore => page == 0xFFFF && feature == 65,
            Family.R5Ultra => usage == 0xFFFF0000 && feature == 65 && input == 0 && output == 0,
            Family.ViaDongle => usage == 0xFF600061 && duplex && input == 33 && feature == 0,
            Family.Quantum => page == 0xFF12 && feature is >= 11 and <= 512 && input is >= 16 and <= 512,
            Family.Nari => usage == 0xFF000001 && feature == 64,
            _ => false
        };
    }
}
