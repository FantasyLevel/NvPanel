namespace NvPanel.Core;

public static class DrsCatalog
{
    private static DrsOption O(string label, uint value) => new(label, value);
    private static Dictionary<uint, DrsOption> Map(params DrsOption[] options) => options.ToDictionary(o => o.Value);

    public static readonly IReadOnlyList<DrsSettingDef> All = Build();

    private static List<DrsSettingDef> Build()
    {
        const string perf = "Performance & Latency";
        const string aa = "Anti-aliasing";
        const string tex = "Texture Filtering";
        const string ao = "Ambient occlusion";

        var list = new List<DrsSettingDef>
        {
            new()
            {
                Key = "vsync", Group = perf, Name = "Vertical sync", Id = 0x00A879CF, DefaultValue = 0x60925292,
                Description = "Synchronizes frame rate with the display refresh rate to prevent tearing. Off lowers latency but may tear.",
                Options = Map(
                    O("Use the 3D application setting", 0x60925292), O("On", 0x47814940), O("Off", 0x08416747),
                    O("Fast Sync", 0x18888888), O("1/2 refresh rate", 0x32610244), O("1/3 refresh rate", 0x71271021), O("1/4 refresh rate", 0x13245256)),
            },
            new()
            {
                Key = "prerender", Group = perf, Name = "Maximum pre-rendered frames", Id = 0x007BA09E, DefaultValue = 0,
                Description = "Number of frames the CPU may queue ahead of the GPU. Lower values reduce input latency; higher values can smooth frame pacing.",
                Options = Map(O("Use the 3D application setting", 0), O("1", 1), O("2", 2), O("3", 3), O("4", 4)),
            },
            new()
            {
                Key = "power", Group = perf, Name = "Power management mode", Id = 0x1057EB71, DefaultValue = 0,
                Description = "Controls how the GPU balances performance and power in 3D apps. Prefer maximum performance reduces downclocking but increases heat and power draw.",
                Options = Map(O("Adaptive", 0), O("Prefer maximum performance", 1), O("Optimal power", 5)),
            },
            new()
            {
                Key = "refresh", Group = perf, Name = "Preferred refresh rate", Id = 0x0064B541, DefaultValue = 0,
                Description = "On high-refresh displays, makes the highest available refresh rate available to 3D applications.",
                Options = Map(O("Use the 3D application setting", 0), O("Highest available", 1)),
            },
            new()
            {
                Key = "triple", Group = perf, Name = "Triple buffering", Id = 0x20FDD1F9, DefaultValue = 0,
                Description = "Enables triple buffering for OpenGL apps, smoothing frame pacing when V-Sync is on.",
                Options = Map(O("Off", 0), O("On", 1)),
            },
            new()
            {
                Key = "thread", Group = perf, Name = "Threaded optimization", Id = 0x20C1221E, DefaultValue = 0,
                Description = "Lets the driver manage worker threads on multi-core CPUs. Auto is recommended for most cases.",
                Options = Map(O("Auto", 0), O("On", 1), O("Off", 2)),
            },
            new()
            {
                Key = "shader_cache", Group = perf, Name = "Shader cache", Id = 0x00198FFF, DefaultValue = 1,
                Description = "Caches compiled shaders to reduce stutter when games reload or encounter new scenes.",
                Options = Map(O("On", 1), O("Off", 0)),
            },

            new()
            {
                Key = "aa_mode", Group = aa, Name = "Anti-aliasing - Mode", Id = 0x107EFC5B, DefaultValue = 0,
                Description = "Choose whether the application or the driver controls multisample anti-aliasing (MSAA).",
                Options = Map(O("Application-controlled", 0), O("Override any application setting", 1), O("Enhance the application setting", 2)),
            },
            new()
            {
                Key = "aa_setting", Group = aa, Name = "Anti-aliasing - Setting", Id = 0x10D773D2, DefaultValue = 0,
                Description = "Sets the MSAA / CSAA sample level. Only effective when Anti-aliasing - Mode is set to Override or Enhance.",
                Options = Map(
                    O("Application-controlled / Off", 0), O("2x", 0x0E), O("2xQ", 0x0F), O("4x", 0x10),
                    O("8x (CSAA)", 0x26), O("16x (CSAA)", 0x27), O("8xQ", 0x25), O("16xQ", 0x28), O("32x (CSAA)", 0x1D)),
            },
            new()
            {
                Key = "fxaa", Group = aa, Name = "FXAA", Id = 0x1074C972, DefaultValue = 0,
                Description = "Driver-level Fast Approximate Anti-Aliasing, smoothing geometric edges at very low performance cost.",
                Options = Map(O("Off", 0), O("On", 1)),
            },
            new()
            {
                Key = "transparency", Group = aa, Name = "Anti-aliasing - Transparency", Id = 0x10D48A85, DefaultValue = 0,
                Description = "Controls anti-aliasing for alpha-tested edges such as grass and fences. Supersampling looks better but costs more performance.",
                Options = Map(
                    O("Off / Multisample", 0), O("Supersampling", 0x23), O("2x Supersampling", 0x14), O("4x Supersampling", 0x24), O("8x Supersampling", 0x34),
                    O("2x Sparse Grid Supersampling", 0x18), O("4x Sparse Grid Supersampling", 0x28), O("8x Sparse Grid Supersampling", 0x38)),
            },

            new()
            {
                Key = "aniso", Group = tex, Name = "Anisotropic filtering", Id = 0x10D2BB16, DefaultValue = 0,
                CompanionId = 0x101E61A9,
                Description = "Improves texture clarity at oblique angles. Higher levels sharpen distant floors and walls at a higher performance cost.",
                Options = Map(O("Application-controlled", 0), O("Off", 1), O("2x", 2), O("4x", 3), O("8x", 4), O("16x", 5)),
                PrimaryValue = v => v == 0 ? 0u : 1u,
                CompanionValue = v => v switch { 1 => 0u, 2 => 2u, 3 => 4u, 4 => 8u, 5 => 16u, _ => 0u },
                ReadValue = (primary, level) => primary == 0 ? 0u : level == 2 ? 2u : level == 4 ? 3u : level == 8 ? 4u : level == 16 ? 5u : 1u,
            },
            new()
            {
                Key = "tex_quality", Group = tex, Name = "Texture filtering - Quality", Id = 0x00CE2691, DefaultValue = 0,
                Description = "Balances texture filtering quality and performance. High Quality enables trilinear and anisotropic sampling optimizations.",
                Options = Map(O("High quality", 0xFFFFFFF6), O("Quality", 0), O("Performance", 0x0A), O("High performance", 0x14)),
            },
            new()
            {
                Key = "trilinear_opt", Group = tex, Name = "Texture filtering - Trilinear optimization", Id = 0x002ECAF2, DefaultValue = 0,
                Description = "Improves texture filtering performance, with a possible slight reduction in image quality.",
                Options = Map(O("Off", 0), O("On", 1)),
            },
            new()
            {
                Key = "neg_lod", Group = tex, Name = "Texture filtering - Negative LOD bias", Id = 0x0019BB68, DefaultValue = 0,
                Description = "Allows negative LOD bias for sharper textures, which may increase shimmering and aliasing. Clamp is more conservative.",
                Options = Map(O("Allow", 0), O("Clamp", 1)),
            },

            new()
            {
                Key = "ao", Group = ao, Name = "Ambient occlusion", Id = 0x00667329, DefaultValue = 0,
                CompanionId = 0x00664339,
                Description = "Adds soft shadows where objects meet and in corners for more depth. Noticeably increases GPU load.",
                Options = Map(O("Off", 0), O("Low", 1), O("Medium", 2), O("High", 3)),
                PrimaryValue = v => v,
                CompanionValue = v => v == 0 ? null : 1u,
            },
        };
        return list;
    }

    public static readonly IReadOnlyList<string> Groups = new[] { "Performance & Latency", "Anti-aliasing", "Texture Filtering", "Ambient occlusion" };
}
