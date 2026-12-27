namespace JarvisDesktop;

// Made by tools\looks.mjs from ui\shared\data.js. Do not change it here.
public static partial class Looks
{
    public static readonly Look[] All =
    [
        new("monolith", "forest", "Monolith", "forest", "island", "float", 8, "none", true, true, "soft", true, true),
        new("monolith", "city", "Monolith", "city", "island", "float", 8, "none", true, true, "soft", true, true),
        new("monolith", "grey", "Monolith", "grey", "island", "float", 8, "none", true, true, "soft", true, true),
        new("saturn", null, "Saturn", "saturn", "corners", "none", 8, "none", true, true, "soft", true, true),
        new("workbench", null, "Workbench", "workbench", "strip", "side", 0, "tinted", false, true, "quick", false, true),
        new("lean", null, "Lean", "lean", "taskbar", "none", 8, "dark", false, true, "off", false, true)
    ];
    public static readonly Wall[] Walls =
    [
        new("forest", "Forest", 0x9DBD94, 0x10200C, 0x182C0F, 0x0E160B, 45),
        new("city", "Blue city", 0xA0BAF4, 0x0D1A3D, 0x182B62, 0x0B1127, 40),
        new("grey", "Grey forest", 0xEEEEEE, 0x1C1C1B, 0x4C4A49, 0x161716, 46),
        new("saturn", "Saturn", 0xE2CFA6, 0x241D0F, 0x141210, 0x0D0C0A, 60),
        new("workbench", "Workbench", 0xFF9D57, 0x2B1303, 0x0D262B, 0x0B1B1F, 40),
        new("lean", "Plain", 0x7FC4D6, 0x08242B, 0x222629, 0x131618, 40)
    ];
}
