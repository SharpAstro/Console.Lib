using System.Runtime.InteropServices;
using System.Text.Json;
using DIR.Lib;
using SharpAstro.AppShell;

namespace Console.Lib;

/// <summary>
/// Reads the colour scheme of the Windows Terminal profile this process runs in, for
/// <see cref="TerminalPalette.FromEnvironment"/>. The tab's profile is <c>WT_PROFILE_ID</c>; its scheme is resolved as
/// the terminal resolves it, from the user's <c>settings.json</c> over the built-in <c>defaults.json</c> in the
/// terminal's package:
/// <list type="number">
/// <item>The profile's <c>colorScheme</c>, else <c>profiles.defaults</c>', else the built-in profile's, else
/// "Campbell", the terminal's default.</item>
/// <item>A scheme given as <c>{ "light": ..., "dark": ... }</c> follows the terminal's theme: <c>theme</c> (settings,
/// else the built-in "dark"), looked up in <c>themes</c> for its <c>window.applicationTheme</c>; "system" follows the
/// desktop's app mode (SharpAstro.AppShell's <see cref="DesktopAppearance"/>), and an unknown mode reads as light,
/// as Windows has it by default.</item>
/// <item>The scheme's colours come from the user's scheme of that name, else the built-in one, colour by colour, as
/// the terminal layers them; the profile's own <c>foreground</c> and <c>background</c> win over the scheme's.</item>
/// </list>
/// Not followed: a profile's <c>unfocusedAppearance</c>, transparency (<c>opacity</c>, acrylic), which shows the desktop
/// through the background, and a background image. With the stable and the Preview build both installed, the stable
/// build's settings are read first.
/// </summary>
internal static class WindowsTerminalPalette
{
    private const string StableFamily = "Microsoft.WindowsTerminal_8wekyb3d8bbwe";
    private const string PreviewFamily = "Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe";
    private const string DefaultScheme = "Campbell";

    private static readonly JsonDocumentOptions Lenient = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>The 16 colours by the names a Windows Terminal scheme gives them, in SGR order.</summary>
    private static readonly string[] SchemeKeys =
    [
        "black", "red", "green", "yellow", "blue", "purple", "cyan", "white",
        "brightBlack", "brightRed", "brightGreen", "brightYellow", "brightBlue", "brightPurple", "brightCyan", "brightWhite",
    ];

    /// <summary>
    /// Campbell, the terminal's default scheme (defaults.json of Windows Terminal 1.25), for when the built-in schemes
    /// cannot be read (an unpackaged terminal): black..brightWhite, then foreground and background.
    /// </summary>
    private static readonly string[] Campbell =
    [
        "#0C0C0C", "#C50F1F", "#13A10E", "#C19C00", "#0037DA", "#881798", "#3A96DD", "#CCCCCC",
        "#767676", "#E74856", "#16C60C", "#F9F1A5", "#3B78FF", "#B4009E", "#61D6D6", "#F2F2F2",
        "#CCCCCC", "#0C0C0C",
    ];

    /// <summary>
    /// Campbell's 16 colours, black..brightWhite, without its foreground and background: the one copy of the values,
    /// used by <see cref="TerminalPalette.FromEnvironment"/> as its guess where the palette is not known.
    /// </summary>
    internal static RGBAColor32[] CampbellColors()
    {
        var colors = new RGBAColor32[16];
        for (var i = 0; i < 16; i++)
        {
            TerminalPalette.TryParseColor(Campbell[i], out colors[i]);
        }

        return colors;
    }

    /// <summary>
    /// WT_SESSION and WT_PROFILE_ID are inherited by whatever a tab starts, such as VS Code's terminal, which sets
    /// TERM_PROGRAM (Windows Terminal does not) and shows its own scheme. Cheap evidence of another host.
    /// </summary>
    internal static bool IsOtherTerminalHost(string? termProgram) => !string.IsNullOrEmpty(termProgram);

    internal static TerminalPalette? FromEnvironment(out string reason)
    {
        if (!OperatingSystem.IsWindows())
        {
            reason = "not Windows, and the terminal was not asked";
            return null;
        }

        if (Environment.GetEnvironmentVariable("WT_SESSION") is null)
        {
            reason = "not in Windows Terminal (WT_SESSION is not set), and the terminal was not asked";
            return null;
        }

        if (IsOtherTerminalHost(Environment.GetEnvironmentVariable("TERM_PROGRAM")))
        {
            reason = "WT_SESSION is inherited from a Windows Terminal tab, but this process runs in another terminal "
                + "host (TERM_PROGRAM is set), whose colours are not the tab's";
            return null;
        }

        var profile = Environment.GetEnvironmentVariable("WT_PROFILE_ID");
        if (string.IsNullOrWhiteSpace(profile))
        {
            reason = "in Windows Terminal, but WT_PROFILE_ID is not set, so the tab's profile is not known";
            return null;
        }

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        (string? Family, string Settings)[] installs =
        [
            (StableFamily, Path.Combine(local, "Packages", StableFamily, "LocalState", "settings.json")),
            (PreviewFamily, Path.Combine(local, "Packages", PreviewFamily, "LocalState", "settings.json")),
            (null, Path.Combine(local, "Microsoft", "Windows Terminal", "settings.json")),
        ];

        foreach (var (family, settingsPath) in installs)
        {
            if (!File.Exists(settingsPath))
            {
                continue;
            }

            var defaultsPath = family is null ? null : PackageDefaults(family);
            var defaults = defaultsPath is not null && File.Exists(defaultsPath) ? File.ReadAllText(defaultsPath) : null;
            return Resolve(File.ReadAllText(settingsPath), defaults, profile, DesktopAppearance.Mode, out reason);
        }

        reason = "in Windows Terminal, but no settings.json was found";
        return null;
    }

    /// <summary>
    /// Resolves the scheme of profile <paramref name="profileGuid"/> from the user's settings and the built-in
    /// defaults (null where they could not be read); <paramref name="desktopMode"/> settles a theme that follows the
    /// system. Null when the profile or its scheme is not found, with the reason.
    /// </summary>
    internal static TerminalPalette? Resolve(string settingsJson, string? defaultsJson, string profileGuid,
        AppMode desktopMode, out string reason)
    {
        using var settings = JsonDocument.Parse(settingsJson, Lenient);
        using var defaults = defaultsJson is null ? null : JsonDocument.Parse(defaultsJson, Lenient);
        var s = settings.RootElement;
        var d = defaults?.RootElement;

        var (profile, profileDefaults) = Profiles(s, profileGuid);
        var (builtInProfile, _) = d is { } dr ? Profiles(dr, profileGuid) : (null, null);
        if (profile is null && builtInProfile is null)
        {
            reason = $"Windows Terminal has no profile {profileGuid} in its settings";
            return null;
        }

        var (schemeName, themeNote) = Property(profile, profileDefaults, builtInProfile, "colorScheme") is { } schemeValue
            ? SchemeName(schemeValue, s, d, desktopMode)
            : (DefaultScheme, "");
        if (schemeName is null)
        {
            reason = "the profile's colorScheme is neither a name nor a light/dark pair";
            return null;
        }

        var userScheme = FindNamed(s, "schemes", schemeName);
        var builtInScheme = d is { } d2 ? FindNamed(d2, "schemes", schemeName) : null;
        var useCampbell = userScheme is null && builtInScheme is null && schemeName == DefaultScheme;
        if (userScheme is null && builtInScheme is null && !useCampbell)
        {
            reason = $"Windows Terminal's scheme \"{schemeName}\" was not found"
                + (defaults is null ? " (its built-in schemes could not be read)" : "");
            return null;
        }

        Span<RGBAColor32> colors = stackalloc RGBAColor32[16];
        for (var i = 0; i < 16; i++)
        {
            var hex = useCampbell ? Campbell[i] : SchemeColor(userScheme, builtInScheme, SchemeKeys[i]);
            if (hex is null || !TerminalPalette.TryParseColor(hex, out colors[i]))
            {
                reason = $"Windows Terminal's scheme \"{schemeName}\" has no usable \"{SchemeKeys[i]}\"";
                return null;
            }
        }

        var foreground = ProfileColor(profile, profileDefaults, "foreground")
            ?? Color(useCampbell ? Campbell[16] : SchemeColor(userScheme, builtInScheme, "foreground"));
        var background = ProfileColor(profile, profileDefaults, "background")
            ?? Color(useCampbell ? Campbell[17] : SchemeColor(userScheme, builtInScheme, "background"));

        var profileName = Property(profile, null, builtInProfile, "name") is { ValueKind: JsonValueKind.String } n
            ? n.GetString()
            : profileGuid;
        reason = "";
        return TerminalPalette.Create(colors, foreground, background, TerminalPaletteSource.WindowsTerminalSettings,
            $"Windows Terminal scheme \"{schemeName}\" of profile \"{profileName}\"{themeNote}"
            + (useCampbell ? " (the terminal's default, as its built-in schemes could not be read)" : ""));
    }

    /// <summary>The scheme name a <c>colorScheme</c> value gives: a name, or a light/dark pair settled by the theme.</summary>
    private static (string? Name, string Note) SchemeName(JsonElement value, JsonElement settings, JsonElement? defaults,
        AppMode desktopMode)
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            return (value.GetString(), "");
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            return (null, "");
        }

        var (dark, why) = ThemeIsDark(settings, defaults, desktopMode);
        return value.TryGetProperty(dark ? "dark" : "light", out var pick) && pick.ValueKind == JsonValueKind.String
            ? (pick.GetString(), $", the {(dark ? "dark" : "light")} half of its pair ({why})")
            : (null, "");
    }

    /// <summary>Whether the terminal's application theme is dark, and why.</summary>
    private static (bool Dark, string Why) ThemeIsDark(JsonElement settings, JsonElement? defaults, AppMode desktopMode)
    {
        var theme = settings.TryGetProperty("theme", out var t) ? t
            : defaults is { } d && d.TryGetProperty("theme", out var dt) ? dt
            : default;
        string? themeName = null;
        if (theme.ValueKind == JsonValueKind.String)
        {
            themeName = theme.GetString();
        }
        else if (theme.ValueKind == JsonValueKind.Object)
        {
            // A theme pair: the terminal picks its half by the system's mode.
            var half = desktopMode == AppMode.Dark ? "dark" : "light";
            themeName = theme.TryGetProperty(half, out var h) && h.ValueKind == JsonValueKind.String ? h.GetString() : null;
        }

        themeName ??= "dark";
        var named = FindNamed(settings, "themes", themeName) ?? (defaults is { } d2 ? FindNamed(d2, "themes", themeName) : null);
        var application = named is { } nt && nt.TryGetProperty("window", out var w) && w.ValueKind == JsonValueKind.Object
            && w.TryGetProperty("applicationTheme", out var a) && a.ValueKind == JsonValueKind.String
                ? a.GetString()
                : named is null ? themeName : "system";   // Windows Terminal's default applicationTheme is "system"

        return application switch
        {
            "light" => (false, $"theme \"{themeName}\" is light"),
            "system" => desktopMode == AppMode.Dark
                ? (true, $"theme \"{themeName}\" follows Windows, which is dark")
                : (false, $"theme \"{themeName}\" follows Windows, which is "
                    + (desktopMode == AppMode.Light ? "light" : "taken as light, its mode not being known")),
            _ => (true, $"theme \"{themeName}\" is dark"),
        };
    }

    /// <summary>The profile with <paramref name="guid"/> and <c>profiles.defaults</c>, in either settings layout.</summary>
    private static (JsonElement? Profile, JsonElement? Defaults) Profiles(JsonElement root, string guid)
    {
        if (!root.TryGetProperty("profiles", out var profiles))
        {
            return (null, null);
        }

        JsonElement? defaults = null;
        var list = profiles;
        if (profiles.ValueKind == JsonValueKind.Object)
        {
            if (profiles.TryGetProperty("defaults", out var pd) && pd.ValueKind == JsonValueKind.Object) defaults = pd;
            if (!profiles.TryGetProperty("list", out list)) return (null, defaults);
        }

        if (list.ValueKind != JsonValueKind.Array)
        {
            return (null, defaults);
        }

        var want = guid.Trim().Trim('{', '}');
        foreach (var p in list.EnumerateArray())
        {
            if (p.ValueKind == JsonValueKind.Object && p.TryGetProperty("guid", out var g) && g.ValueKind == JsonValueKind.String
                && string.Equals(g.GetString()?.Trim().Trim('{', '}'), want, StringComparison.OrdinalIgnoreCase))
            {
                return (p, defaults);
            }
        }

        return (null, defaults);
    }

    private static JsonElement? Property(JsonElement? profile, JsonElement? profileDefaults, JsonElement? builtIn, string key)
    {
        foreach (var source in (ReadOnlySpan<JsonElement?>)[profile, profileDefaults, builtIn])
        {
            if (source is { } e && e.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null)
            {
                return v;
            }
        }

        return null;
    }

    private static JsonElement? FindNamed(JsonElement root, string arrayKey, string name)
    {
        if (!root.TryGetProperty(arrayKey, out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var e in array.EnumerateArray())
        {
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String
                && n.GetString() == name)
            {
                return e;
            }
        }

        return null;
    }

    private static string? SchemeColor(JsonElement? user, JsonElement? builtIn, string key)
    {
        foreach (var scheme in (ReadOnlySpan<JsonElement?>)[user, builtIn])
        {
            if (scheme is { } e && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String)
            {
                return v.GetString();
            }
        }

        return null;
    }

    private static RGBAColor32? ProfileColor(JsonElement? profile, JsonElement? profileDefaults, string key)
        => Property(profile, profileDefaults, null, key) is { ValueKind: JsonValueKind.String } v ? Color(v.GetString()) : null;

    private static RGBAColor32? Color(string? hex)
        => hex is not null && TerminalPalette.TryParseColor(hex.Length == 9 ? hex[..7] : hex, out var c) ? c : null;

    /// <summary>The built-in <c>defaults.json</c> of the installed package of <paramref name="family"/>, or null.</summary>
    private static string? PackageDefaults(string family)
    {
        try
        {
            uint count = 0, length = 0;
            if (GetPackagesByPackageFamily(family, ref count, IntPtr.Zero, ref length, IntPtr.Zero) != ErrorInsufficientBuffer
                || count == 0)
            {
                return null;
            }

            var names = Marshal.AllocHGlobal((int)count * IntPtr.Size);
            var buffer = Marshal.AllocHGlobal((int)length * sizeof(char));
            try
            {
                if (GetPackagesByPackageFamily(family, ref count, names, ref length, buffer) != 0)
                {
                    return null;
                }

                var fullName = Marshal.PtrToStringUni(Marshal.ReadIntPtr(names));
                if (fullName is null)
                {
                    return null;
                }

                uint pathLength = 0;
                if (GetPackagePathByFullName(fullName, ref pathLength, null) != ErrorInsufficientBuffer)
                {
                    return null;
                }

                var path = new char[pathLength];
                return GetPackagePathByFullName(fullName, ref pathLength, path) == 0
                    ? Path.Combine(new string(path, 0, (int)pathLength - 1), "defaults.json")
                    : null;
            }
            finally
            {
                Marshal.FreeHGlobal(names);
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException)
        {
            return null;
        }
    }

    private const int ErrorInsufficientBuffer = 122;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetPackagesByPackageFamily(string packageFamilyName, ref uint count, IntPtr packageFullNames,
        ref uint bufferLength, IntPtr buffer);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetPackagePathByFullName(string packageFullName, ref uint pathLength, [Out] char[]? path);
}
