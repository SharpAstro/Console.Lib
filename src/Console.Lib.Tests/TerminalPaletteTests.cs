using System.Text;
using DIR.Lib;
using SharpAstro.AppShell;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

public class TerminalPaletteTests
{
    private static RGBAColor32 Rgb(byte r, byte g, byte b) => new(r, g, b, 0xff);

    private static RGBAColor32 Hex(string hex)
    {
        TerminalPalette.TryParseColor(hex, out var c).ShouldBeTrue(hex);
        return c;
    }

    /// <summary>Windows Terminal 1.25's Campbell, as defaults.json has it: black..brightWhite.</summary>
    private static readonly string[] CampbellHex =
    [
        "#0C0C0C", "#C50F1F", "#13A10E", "#C19C00", "#0037DA", "#881798", "#3A96DD", "#CCCCCC",
        "#767676", "#E74856", "#16C60C", "#F9F1A5", "#3B78FF", "#B4009E", "#61D6D6", "#F2F2F2",
    ];

    private static readonly string[] OneHalfLightHex =
    [
        "#383A42", "#E45649", "#50A14F", "#C18301", "#0184BC", "#A626A4", "#0997B3", "#FAFAFA",
        "#4F525D", "#DF6C75", "#98C379", "#E4C07A", "#61AFEF", "#C577DD", "#56B5C1", "#FFFFFF",
    ];

    internal static TerminalPalette Campbell() => TerminalPalette.Create(CampbellHex.Select(Hex).ToArray(),
        Hex("#CCCCCC"), Hex("#0C0C0C"), TerminalPaletteSource.WindowsTerminalSettings, "Campbell");

    internal static TerminalPalette OneHalfLight() => TerminalPalette.Create(OneHalfLightHex.Select(Hex).ToArray(),
        Hex("#383A42"), Hex("#FAFAFA"), TerminalPaletteSource.WindowsTerminalSettings, "One Half Light");

    // ----- colour specs -----

    [Theory]
    [InlineData("rgb:cccc/cccc/cccc", 0xcc, 0xcc, 0xcc)]   // Windows Terminal, xterm: four digits a component
    [InlineData("rgb:c1c1/9c9c/0000", 0xc1, 0x9c, 0x00)]
    [InlineData("rgb:ff/80/00", 0xff, 0x80, 0x00)]
    [InlineData("rgb:f/0/8", 0xff, 0x00, 0x88)]           // one digit scales to 8 bits
    [InlineData("RGB:FFFF/0000/FFFF", 0xff, 0x00, 0xff)]
    [InlineData("#c19c00", 0xc1, 0x9c, 0x00)]
    [InlineData("#f08", 0xff, 0x00, 0x88)]
    [InlineData("#ffff00000000", 0xff, 0x00, 0x00)]
    public void TryParseColor_ReadsTheFormsTerminalsAnswerWith(string spec, int r, int g, int b)
    {
        TerminalPalette.TryParseColor(spec, out var c).ShouldBeTrue();
        c.ShouldBe(Rgb((byte)r, (byte)g, (byte)b));
    }

    [Theory]
    [InlineData("")]
    [InlineData("rgb:")]
    [InlineData("rgb:ff/ff")]
    [InlineData("rgb:fffff/0/0")]
    [InlineData("rgb:gg/00/00")]
    [InlineData("#12345")]
    [InlineData("red")]
    public void TryParseColor_RefusesWhatItCannotRead(string spec) => TerminalPalette.TryParseColor(spec, out _).ShouldBeFalse();

    // ----- answers to the queries -----

    /// <summary>What Windows Terminal 1.25 answered on this machine on 2026-12-12, to four OSC 4 queries, 10, 11 and DA1.</summary>
    private const string WindowsTerminalAnswer =
        "\e]10;rgb:cccc/cccc/cccc\e\\\e]11;rgb:0c0c/0c0c/0c0c\e\\\e]4;0;rgb:0c0c/0c0c/0c0c\e\\"
        + "\e]4;3;rgb:c1c1/9c9c/0000\e\\\e]4;5;rgb:8888/1717/9898\e\\\e]4;11;rgb:f9f9/f1f1/a5a5\e\\"
        + "\e[?61;4;6;7;14;21;22;23;24;28;32;42;52c";

    [Fact]
    public void FromReplies_TakesTheAnswers_AndLeavesTheRestForTheDA1Parse()
    {
        var palette = TerminalPalette.FromReplies(WindowsTerminalAnswer, out var rest).ShouldNotBeNull();
        rest.ShouldBe("\e[?61;4;6;7;14;21;22;23;24;28;32;42;52c");
        palette.Source.ShouldBe(TerminalPaletteSource.Terminal);
        palette.Foreground.ShouldBe(Rgb(0xcc, 0xcc, 0xcc));
        palette.Background.ShouldBe(Rgb(0x0c, 0x0c, 0x0c));
        palette[SgrColor.Black].ShouldBe(Rgb(0x0c, 0x0c, 0x0c));
        palette[SgrColor.Yellow].ShouldBe(Rgb(0xc1, 0x9c, 0x00));
        palette[SgrColor.Magenta].ShouldBe(Rgb(0x88, 0x17, 0x98));
        palette[SgrColor.BrightYellow].ShouldBe(Rgb(0xf9, 0xf1, 0xa5));
        palette[SgrColor.Red].ShouldBe(SgrColor.Red.ToRgba(), "what was not answered stays nominal");
        palette.Description.ShouldContain("4 of 16 colours");
    }

    [Fact]
    public void FromReplies_TakesBelTerminatedAnswers()
    {
        var palette = TerminalPalette.FromReplies("\e]11;rgb:fafa/fafa/fafa\a\e]4;2;#50a14f\a\e[?1;2c", out var rest).ShouldNotBeNull();
        rest.ShouldBe("\e[?1;2c");
        palette.Background.ShouldBe(Rgb(0xfa, 0xfa, 0xfa));
        palette.Foreground.ShouldBeNull();
        palette[SgrColor.Green].ShouldBe(Rgb(0x50, 0xa1, 0x4f));
    }

    [Fact]
    public void FromReplies_NothingAnswered_IsNull_AndTheReplyIsUntouched()
    {
        const string reply = "\e[?2026;2$y\e[?62;4c";
        TerminalPalette.FromReplies(reply, out var rest).ShouldBeNull();
        rest.ShouldBe(reply);
    }

    [Fact]
    public void FromReplies_LeavesOtherOscsAndAnUnfinishedOneAlone()
    {
        const string reply = "\e]8;;https://example.com\e\\\e]11;rgb:00/00/00\e\\\e[?1c\e]4;1;rgb:ff";
        var palette = TerminalPalette.FromReplies(reply, out var rest).ShouldNotBeNull();
        palette.Background.ShouldBe(Rgb(0, 0, 0));
        rest.ShouldBe("\e]8;;https://example.com\e\\\e[?1c\e]4;1;rgb:ff");
    }

    [Fact]
    public void FromReplies_AnAnswerPast15IsTakenButNotCounted()
    {
        var palette = TerminalPalette.FromReplies("\e]4;200;rgb:ff/ff/ff\e\\\e]10;rgb:ff/ff/ff\e\\", out var rest).ShouldNotBeNull();
        rest.ShouldBe("");
        palette.Description.ShouldContain("0 of 16 colours");
    }

    [Fact]
    public void Queries_AskForTheForegroundBackgroundAndAll16()
    {
        TerminalPalette.Queries.ShouldStartWith("\e]10;?\e\\\e]11;?\e\\\e]4;0;?\e\\");
        TerminalPalette.Queries.ShouldEndWith("\e]4;15;?\e\\");
        TerminalPalette.Queries.Split("\e]4;").Length.ShouldBe(17);
    }

    // ----- shown colours -----

    [Fact]
    public void Shown_UnderSgr16_IsThePalettesColourForTheSlotTheEscapeNames()
    {
        var campbell = Campbell();
        campbell.Shown(SgrColor.Yellow.ToRgba(), ColorMode.Sgr16).ShouldBe(Rgb(0xc1, 0x9c, 0x00));
        campbell.Shown(Rgb(0xb0, 0x60, 0x10), ColorMode.Sgr16).ShouldBe(Rgb(0xc1, 0x9c, 0x00), "nearest nominal is yellow");
        campbell.Shown(Rgb(0xb0, 0x60, 0x10), ColorMode.TrueColor).ShouldBe(Rgb(0xb0, 0x60, 0x10), "truecolor is shown as written");
        campbell.Shown(default, ColorMode.Sgr16).Alpha.ShouldBe((byte)0, "unstated stays unstated");
        TerminalPalette.Nominal.Shown(Rgb(0xb0, 0x60, 0x10), ColorMode.Sgr16).ShouldBe(SgrColor.Yellow.ToRgba());
        TerminalPalette.Nominal.Background.ShouldBeNull();
        TerminalPalette.Nominal.Source.ShouldBe(TerminalPaletteSource.Nominal);
    }

    // ----- the probe's reader -----

    [Theory]
    [InlineData("\e[?61;4;6c", true)]
    [InlineData("\e]10;rgb:cccc/cccc/cccc\e\\\e[?62;4c", true)]
    [InlineData("\e[c", true)]
    [InlineData("\e]10;rgb:cccc/cccc/c", false)]   // a hex 'c' inside an OSC answer is not the end
    [InlineData("\e]11;rgb:0c0c/0c0c/0c0c", false)]
    [InlineData("c", false)]
    [InlineData("", false)]
    public void EndsWithDeviceAttributes_OnlyAtDA1sOwnEnd(string reply, bool expected)
        => VirtualTerminal.EndsWithDeviceAttributes(new StringBuilder(reply)).ShouldBe(expected);

    [Fact]
    public async Task ReadResponseAsync_ReadsPastTheHexCsInAnOscAnswer_ToDA1()
    {
        var queue = new Queue<char>(WindowsTerminalAnswer);
        var reply = await VirtualTerminal.ReadResponseAsync(VirtualTerminal.EndsWithDeviceAttributes,
            () => queue.Count > 0, queue.Dequeue, _ => Task.CompletedTask);
        reply.ShouldBe(WindowsTerminalAnswer);
    }

    // ----- Windows Terminal's settings -----

    private const string ProfileGuid = "{574e775e-4f2a-5b96-ac1e-a2962a402336}";
    private const string WindowsPowerShellGuid = "{61c54bbd-c2c6-5271-96e7-009a87ff44bf}";

    private static string SchemeJson(string name, string[] colors, string fg, string bg)
    {
        string[] keys = ["black", "red", "green", "yellow", "blue", "purple", "cyan", "white", "brightBlack", "brightRed",
            "brightGreen", "brightYellow", "brightBlue", "brightPurple", "brightCyan", "brightWhite"];
        var pairs = keys.Select((k, i) => $"\"{k}\": \"{colors[i]}\"");
        return $"{{ \"name\": \"{name}\", \"foreground\": \"{fg}\", \"background\": \"{bg}\", {string.Join(", ", pairs)} }}";
    }

    /// <summary>The shape of Windows Terminal 1.25's defaults.json, cut to what the resolver reads.</summary>
    private static readonly string Defaults = $$"""
        // THIS IS AN AUTO-GENERATED FILE!
        {
            "theme": "dark",
            "profiles": [
                { "guid": "{{WindowsPowerShellGuid}}", "name": "Windows PowerShell", "colorScheme": "Campbell", },
            ],
            "schemes": [
                {{SchemeJson("Campbell", CampbellHex, "#CCCCCC", "#0C0C0C")}},
                {{SchemeJson("One Half Light", OneHalfLightHex, "#383A42", "#FAFAFA")}},
            ],
            "themes": [
                { "name": "light", "window": { "applicationTheme": "light" } },
                { "name": "dark", "window": { "applicationTheme": "dark" } },
                { "name": "system", "window": { "applicationTheme": "system" } },
                { "name": "legacySystem", "window": { "applicationTheme": "system" } },
            ],
        }
        """;

    private static string Settings(string profileExtra = "", string top = "", string defaultsExtra = "") => $$"""
        {
            // the user's settings, with comments and trailing commas as Windows Terminal writes and allows them
            {{top}}
            "profiles": {
                "defaults": { {{defaultsExtra}} },
                "list": [
                    { "guid": "{{ProfileGuid}}", "name": "PowerShell", "source": "Windows.Terminal.PowershellCore", {{profileExtra}} },
                ],
            },
            "schemes": [],
        }
        """;

    private static TerminalPalette Resolve(string settings, AppMode mode = AppMode.Unknown, string guid = ProfileGuid, string? defaults = null)
    {
        var palette = WindowsTerminalPalette.Resolve(settings, defaults ?? Defaults, guid, mode, out var reason);
        palette.ShouldNotBeNull(reason);
        palette.Source.ShouldBe(TerminalPaletteSource.WindowsTerminalSettings);
        return palette;
    }

    [Fact]
    public void Wt_AProfileWithNoScheme_IsCampbell_TheTerminalsDefault()
    {
        var p = Resolve(Settings());
        p[SgrColor.Yellow].ShouldBe(Hex("#C19C00"));
        p.Background.ShouldBe(Hex("#0C0C0C"));
        p.Foreground.ShouldBe(Hex("#CCCCCC"));
        p.Description.ShouldBe("Windows Terminal scheme \"Campbell\" of profile \"PowerShell\"");
    }

    [Fact]
    public void Wt_TheProfilesScheme_WinsOverProfilesDefaults()
    {
        Resolve(Settings("\"colorScheme\": \"One Half Light\"", defaultsExtra: "\"colorScheme\": \"Campbell\""))
            .Background.ShouldBe(Hex("#FAFAFA"));
        Resolve(Settings(defaultsExtra: "\"colorScheme\": \"One Half Light\"")).Background.ShouldBe(Hex("#FAFAFA"));
    }

    [Fact]
    public void Wt_ABuiltInProfileTakesItsBuiltInScheme_AndTheUsersSettingsOverIt()
    {
        var settings = $$"""{ "profiles": { "list": [ { "guid": "{{WindowsPowerShellGuid}}", "hidden": false } ] } }""";
        Resolve(settings, guid: WindowsPowerShellGuid).Description.ShouldContain("\"Campbell\" of profile \"Windows PowerShell\"");
    }

    [Theory]
    [InlineData("", AppMode.Light, "Campbell")]                          // the built-in theme is "dark"
    [InlineData("\"theme\": \"light\",", AppMode.Dark, "One Half Light")]
    [InlineData("\"theme\": \"dark\",", AppMode.Light, "Campbell")]
    [InlineData("\"theme\": \"system\",", AppMode.Light, "One Half Light")]
    [InlineData("\"theme\": \"system\",", AppMode.Dark, "Campbell")]
    [InlineData("\"theme\": \"system\",", AppMode.Unknown, "One Half Light")]   // Windows is light unless told
    [InlineData("\"theme\": \"legacySystem\",", AppMode.Dark, "Campbell")]
    public void Wt_ALightDarkPair_FollowsTheTerminalsTheme(string theme, AppMode desktop, string expected)
    {
        var p = Resolve(Settings("\"colorScheme\": { \"light\": \"One Half Light\", \"dark\": \"Campbell\" }", top: theme), desktop);
        p.Description.ShouldStartWith($"Windows Terminal scheme \"{expected}\"");
        p.Background.ShouldBe(Hex(expected == "Campbell" ? "#0C0C0C" : "#FAFAFA"));
    }

    [Fact]
    public void Wt_ABuiltInProfile_TheUsersEntryAndThenProfilesDefaults_WinOverItsBuiltInScheme()
    {
        var entry = $$"""{ "profiles": { "list": [ { "guid": "{{WindowsPowerShellGuid}}", "colorScheme": "One Half Light" } ] } }""";
        Resolve(entry, guid: WindowsPowerShellGuid).Background.ShouldBe(Hex("#FAFAFA"));

        var defaults = $$"""{ "profiles": { "defaults": { "colorScheme": "One Half Light" }, "list": [ { "guid": "{{WindowsPowerShellGuid}}" } ] } }""";
        Resolve(defaults, guid: WindowsPowerShellGuid).Background.ShouldBe(Hex("#FAFAFA"));
    }

    private const string Pair = "\"colorScheme\": { \"light\": \"One Half Light\", \"dark\": \"Campbell\" }";

    [Theory]
    [InlineData(AppMode.Light, "One Half Light")]
    [InlineData(AppMode.Dark, "Campbell")]
    public void Wt_AThemePair_TakesItsHalfByTheDesktopMode(AppMode desktop, string expected)
    {
        var p = Resolve(Settings(Pair, top: "\"theme\": { \"light\": \"light\", \"dark\": \"dark\" },"), desktop);
        p.Description.ShouldStartWith($"Windows Terminal scheme \"{expected}\"");
    }

    [Theory]
    [InlineData("light", AppMode.Dark, "One Half Light")]
    [InlineData("dark", AppMode.Light, "Campbell")]
    [InlineData("system", AppMode.Dark, "Campbell")]     // no applicationTheme: Windows Terminal's default is "system"
    [InlineData("system", AppMode.Light, "One Half Light")]
    public void Wt_AThemeInTheUsersOwnThemes_IsRead_AndNoApplicationThemeMeansSystem(string application, AppMode desktop, string expected)
    {
        var window = application == "system" ? "" : $"\"window\": {{ \"applicationTheme\": \"{application}\" }}";
        var top = $"\"theme\": \"mine\", \"themes\": [ {{ \"name\": \"mine\", {window} }} ],";
        var p = Resolve(Settings(Pair, top: top), desktop);
        p.Description.ShouldStartWith($"Windows Terminal scheme \"{expected}\"");
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("vscode", true)]
    public void Wt_AnotherTerminalHost_IsNotTrustedForTheTabsScheme(string? termProgram, bool other)
        => WindowsTerminalPalette.IsOtherTerminalHost(termProgram).ShouldBe(other);

    [Fact]
    public async Task ReadResponseAsync_ASlowLink_KeepsWaitingOnceItHasStartedAnswering()
    {
        // Two chars with 30 empty polls between them: more than the 10 allowed before any reply, fine after one.
        var chars = new Queue<char>("ab");
        var gap = 0;
        var reply = await VirtualTerminal.ReadResponseAsync(r => r.Length == 2,
            () => chars.Count == 2 || (chars.Count == 1 && gap >= 30), chars.Dequeue, _ => { gap++; return Task.CompletedTask; });
        reply.ShouldBe("ab");
    }

    [Fact]
    public void Wt_AUsersSchemeOfABuiltInName_OverridesItColourByColour()
    {
        var settings = Settings().Replace("\"schemes\": [],", "\"schemes\": [ { \"name\": \"Campbell\", \"yellow\": \"#FFD700\" } ],");
        var p = Resolve(settings);
        p[SgrColor.Yellow].ShouldBe(Hex("#FFD700"));
        p[SgrColor.Red].ShouldBe(Hex("#C50F1F"), "the rest comes from the built-in scheme");
    }

    [Fact]
    public void Wt_TheProfilesOwnColours_WinOverTheSchemes()
    {
        var p = Resolve(Settings("\"background\": \"#012456\", \"foreground\": \"#EEEDF0\""));
        p.Background.ShouldBe(Hex("#012456"));
        p.Foreground.ShouldBe(Hex("#EEEDF0"));
    }

    [Fact]
    public void Wt_TheLegacyProfilesArray_IsRead()
    {
        var settings = $$"""{ "profiles": [ { "guid": "{{ProfileGuid}}", "name": "Old", "colorScheme": "One Half Light" } ] }""";
        Resolve(settings).Background.ShouldBe(Hex("#FAFAFA"));
    }

    [Fact]
    public void Wt_WithoutTheBuiltInSchemes_CampbellStillResolves_AndOthersDoNot()
    {
        var campbell = WindowsTerminalPalette.Resolve(Settings(), null, ProfileGuid, AppMode.Dark, out _).ShouldNotBeNull();
        campbell[SgrColor.Yellow].ShouldBe(Hex("#C19C00"));
        campbell.Description.ShouldContain("could not be read");

        WindowsTerminalPalette.Resolve(Settings("\"colorScheme\": \"One Half Light\""), null, ProfileGuid, AppMode.Dark, out var why)
            .ShouldBeNull();
        why.ShouldContain("\"One Half Light\" was not found (its built-in schemes could not be read)");
    }

    [Fact]
    public void Wt_AnUnknownProfileOrScheme_IsNullWithTheReason()
    {
        WindowsTerminalPalette.Resolve(Settings(), Defaults, "{00000000-0000-0000-0000-000000000000}", AppMode.Dark, out var why)
            .ShouldBeNull();
        why.ShouldContain("no profile");
        WindowsTerminalPalette.Resolve(Settings("\"colorScheme\": \"Nope\""), Defaults, ProfileGuid, AppMode.Dark, out why)
            .ShouldBeNull();
        why.ShouldContain("\"Nope\" was not found");
    }

    [Fact]
    public void FromEnvironment_UnderWindowsTerminal_ReadsThisTabsScheme()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("WT_SESSION") is not null
            && Environment.GetEnvironmentVariable("WT_PROFILE_ID") is not null, "not running inside Windows Terminal");
        // Reads this machine's real settings, so it asserts nothing about which scheme: only that it answers and says why.
        var p = TerminalPalette.FromEnvironment();
        p.Description.ShouldNotBeNullOrWhiteSpace();
        if (p.Source == TerminalPaletteSource.WindowsTerminalSettings) p.Background.ShouldNotBeNull();
        TestContext.Current.SendDiagnosticMessage(p.Description);
    }

    [Fact]
    public void FromEnvironment_OutsideWindowsTerminal_IsAssumed_WithAReason()
    {
        Assert.SkipWhen(Environment.GetEnvironmentVariable("WT_SESSION") is not null, "running inside Windows Terminal");
        var p = TerminalPalette.FromEnvironment();
        p.Source.ShouldBe(TerminalPaletteSource.Assumed);
        p.Description.ShouldStartWith("not known: ");
    }

    [Fact]
    public void AssumedBecause_IsCampbells16_WithNoForegroundOrBackground()
    {
        var p = TerminalPalette.AssumedBecause("the terminal was not asked");
        for (var i = 0; i < 16; i++)
        {
            p[(SgrColor)i].ShouldBe(Hex(CampbellHex[i]), $"slot {i}");
        }

        p.Foreground.ShouldBeNull();
        p.Background.ShouldBeNull();
        p.Source.ShouldBe(TerminalPaletteSource.Assumed);
        p.Description.ShouldStartWith("not known: ");
        p.Description.ShouldContain("the terminal was not asked");
        p.Description.ShouldContain("Campbell");
    }

    [Fact]
    public void TheSourceValues_AreStable()
    {
        ((int)TerminalPaletteSource.Nominal).ShouldBe(0);
        ((int)TerminalPaletteSource.Terminal).ShouldBe(1);
        ((int)TerminalPaletteSource.WindowsTerminalSettings).ShouldBe(2);
        ((int)TerminalPaletteSource.Assumed).ShouldBe(3);
    }

    [Fact]
    public void Nominal_KeepsTheNominal16_AndKnowsNothingElse()
    {
        for (var i = 0; i < 16; i++)
        {
            TerminalPalette.Nominal[(SgrColor)i].ShouldBe(((SgrColor)i).ToRgba(), $"slot {i}");
        }

        TerminalPalette.Nominal.Foreground.ShouldBeNull();
        TerminalPalette.Nominal.Background.ShouldBeNull();
        TerminalPalette.Nominal.Source.ShouldBe(TerminalPaletteSource.Nominal);
    }
}
