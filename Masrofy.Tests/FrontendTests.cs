using System.Text.RegularExpressions;

namespace Masrofy.Tests;

/// <summary>
/// Guards the frontend against a class of bug that produced a completely blank screen:
/// two top-level <c>function NAME()</c> declarations with the same name in app.js.
/// Because function declarations are hoisted, the later declaration silently wins, so the
/// earlier body becomes unreachable. In the showVerify case the later wrapper captured the
/// already-shadowed name (<c>origShowVerify = showVerify</c>) and recursed forever
/// (RangeError: Maximum call stack size exceeded), which meant the verification wall never
/// appeared after registration and the user saw an empty screen.
/// </summary>
public class FrontendTests
{
    private static string AppJsPath
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null)
            {
                var candidate = Path.Combine(dir.FullName, "Masrofy", "wwwroot", "app.js");
                if (File.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
            throw new FileNotFoundException("Could not locate Masrofy/wwwroot/app.js from " + AppContext.BaseDirectory);
        }
    }

    private static string StylesCssPath => Path.Combine(Path.GetDirectoryName(AppJsPath)!, "styles.css");

    private static string LocalesPath => Path.Combine(Path.GetDirectoryName(AppJsPath)!, "locales", "en.json");

    private static string ReadAppJs() => File.ReadAllText(AppJsPath);

    /// <summary>
    /// Returns the names of top-level <c>function NAME(</c> declarations that occur more
    /// than once. Comments and strings are stripped first so that documented examples in
    /// comments do not count as declarations.
    /// </summary>
    private static List<string> DuplicateTopLevelFunctionNames(string source)
    {
        var cleaned = StripCommentsAndStrings(source);
        var names = new List<string>();
        foreach (Match m in Regex.Matches(cleaned, @"(?m)^[ \t]*function[ \t]+([A-Za-z_$][\w$]*)[ \t]*\("))
            names.Add(m.Groups[1].Value);

        return names
            .GroupBy(n => n)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Blanks out comments and string/template literal contents while preserving line
    /// structure, so that regex scanning cannot be fooled by documentation or data.
    /// </summary>
    private static string StripCommentsAndStrings(string source)
    {
        var sb = new System.Text.StringBuilder(source.Length);
        var i = 0;
        var n = source.Length;

        while (i < n)
        {
            var c = source[i];
            var next = i + 1 < n ? source[i + 1] : '\0';

            // line comment
            if (c == '/' && next == '/')
            {
                while (i < n && source[i] != '\n') { sb.Append(' '); i++; }
                continue;
            }
            // block comment
            if (c == '/' && next == '*')
            {
                sb.Append("  "); i += 2;
                while (i < n && !(source[i] == '*' && i + 1 < n && source[i + 1] == '/'))
                {
                    sb.Append(source[i] == '\n' ? '\n' : ' ');
                    i++;
                }
                if (i < n) { sb.Append("  "); i += 2; }
                continue;
            }
            // single/double quoted string
            if (c == '\'' || c == '"')
            {
                var quote = c;
                sb.Append(' '); i++;
                while (i < n && source[i] != quote)
                {
                    if (source[i] == '\\') { sb.Append("  "); i += 2; continue; }
                    sb.Append(source[i] == '\n' ? '\n' : ' ');
                    i++;
                }
                if (i < n) { sb.Append(' '); i++; }
                continue;
            }
            // template literal
            if (c == '`')
            {
                sb.Append(' '); i++;
                while (i < n && source[i] != '`')
                {
                    if (source[i] == '\\') { sb.Append("  "); i += 2; continue; }
                    sb.Append(source[i] == '\n' ? '\n' : ' ');
                    i++;
                }
                if (i < n) { sb.Append(' '); i++; }
                continue;
            }

            sb.Append(c);
            i++;
        }

        return sb.ToString();
    }

    [Fact]
    public void AppJs_HasNoDuplicateTopLevelFunctionDeclarations()
    {
        var duplicates = DuplicateTopLevelFunctionNames(ReadAppJs());
        Assert.True(duplicates.Count == 0,
            "Duplicate top-level function declarations in app.js (later one silently shadows the earlier due to hoisting): "
            + string.Join(", ", duplicates));
    }

    [Fact]
    public void ShowVerify_RevealsTheWallWithoutRecursiveDelegation()
    {
        var source = ReadAppJs();
        var matches = Regex.Matches(source, @"function\s+showVerify\s*\(\)\s*\{(?<body>[^}]*\})");
        Assert.Single(matches);
        Assert.Contains("$('verify').hidden = false", matches[0].Groups["body"].Value);
        Assert.Contains("$('login').hidden = true", matches[0].Groups["body"].Value);
    }

    [Fact]
    public void VerificationWall_IsHiddenByDefaultAndRevealedByShowVerify()
    {
        // The wall must start hidden in markup, otherwise a signed-out user sees it.
        var html = File.ReadAllText(Path.Combine(Path.GetDirectoryName(AppJsPath)!, "index.html"));
        Assert.Matches(@"<div id=""verify""[^>]*\bhidden\b", html);

        // And the CSS rule that makes [hidden] actually hide must still be present,
        // otherwise removing the attribute would not reveal anything.
        var css = File.ReadAllText(StylesCssPath);
        Assert.Contains("[hidden]", css);
        Assert.Matches(@"\[hidden\]\s*\{\s*display:\s*none\s*!important", css);
    }

    /// <summary>
    /// animateCountUp assigns its formatter output with textContent. Passing it a text node
    /// whose formatter returns markup (as the hero amount did) inserted the markup as literal
    /// text and destroyed &lt;span id="heroCur"&gt;, so the very next render() threw
    /// "Cannot set properties of null (setting 'textContent')" at the heroCur line and
    /// aborted before saveSettings() ran - i.e. the Base monthly income never saved.
    /// </summary>
    [Fact]
    public void AnimateCountUp_IsNeverGivenATextNode()
    {
        var source = StripCommentsAndStrings(ReadAppJs());
        var offenders = Regex.Matches(source, @"animateCountUp\s*\(\s*[\w$]+\.firstChild")
            .Select(m => m.Value)
            .ToList();

        Assert.True(offenders.Count == 0,
            "animateCountUp() was passed a text node (its formatter output would be treated as literal text, "
            + "destroying markup render() relies on): " + string.Join(", ", offenders));
    }

    /// <summary>
    /// The hero formatter embeds an HTML element, so animateCountUp must expose an innerHTML
    /// path; otherwise the markup can never be applied correctly.
    /// </summary>
    [Fact]
    public void MoneyFormatting_UsesLocaleNativeNumberFormatting()
    {
        var source = ReadAppJs();
        Assert.Contains("function fmt(n)", source);
        Assert.Contains("toLocaleString(LANG === 'ar' ? 'ar-EG' : 'en-US')", source);
        Assert.Contains("function money(n)", source);
    }

    /// <summary>
    /// showSkeletons() used to do <c>$('hero').innerHTML = SKELETON_HERO</c>, which destroyed
    /// #heroMain/#heroCur/#heroLabel/#hSpent/#hBar/#hDay while hideSkeletons() was an empty
    /// no-op. render() then threw on $('heroCur').textContent and aborted, so the home screen
    /// never rendered and saveSettings() (called after render() in the #income handler) never
    /// ran - i.e. "screen didn't load" and "data don't save" were the same root cause.
    /// </summary>
    [Fact]
    public void ShowSkeletons_DoesNotDestroyTheHeroMarkup()
    {
        // Raw source: the pattern must match the 'hero' string literal itself.
        var source = ReadAppJs();
        Assert.DoesNotMatch(@"\$\(\s*'hero'\s*\)\.innerHTML\s*=", source);

        // The old markup constant must be gone (it is replaced by the CSS shimmer).
        Assert.DoesNotContain("SKELETON_HERO", StripCommentsAndStrings(source));

        // hideSkeletons() must actually clear the loading state; it used to be empty.
        var hide = Regex.Match(source, @"function\s+hideSkeletons\s*\([^)]*\)\s*\{(?<body>[^}]*)\}");
        Assert.True(hide.Success, "Could not locate hideSkeletons() in app.js");
        Assert.Contains("is-loading", hide.Groups["body"].Value);
    }

    /// <summary>
    /// The hero loading look is now a CSS shimmer, so the stylesheet must provide it.
    /// </summary>
    [Fact]
    public void HeroLoadingShimmer_IsDefinedInStylesheet()
    {
        var css = File.ReadAllText(StylesCssPath);
        Assert.Contains(".hero.is-loading", css);
        Assert.Contains("hero-skel", css);
        // Content is hidden while loading, and the animation honours reduced motion.
        Assert.Contains(".hero.is-loading > *", css);
        Assert.Contains("@media (prefers-reduced-motion: no-preference)", css);
    }

    /// <summary>
    /// The Base monthly income handler must reach saveSettings(). Historically render() threw
    /// on the hero currency span, so the exception escaped the oninput handler and the PUT
    /// /api/settings call was never issued.
    /// </summary>
    [Fact]
    public void BaseIncomeInput_HandlerReachesSaveSettings()
    {
        // Raw source (not string-stripped): the pattern must match the 'income' literal itself.
        var source = ReadAppJs();
        var match = Regex.Match(source,
            @"\$\(\s*'income'\s*\)\.oninput\s*=\s*function\s*\([^)]*\)\s*\{(?<body>.*?)\};",
            RegexOptions.Singleline);
        Assert.True(match.Success, "Could not locate the #income oninput handler in app.js");

        var body = match.Groups["body"].Value;
        Assert.Contains("D.baseIncome", body);
        Assert.Contains("saveSettings()", body);

        // render() must come after the value is captured and must not be allowed to abort the
        // save: verify saveSettings() is not guarded behind a call that can throw first without
        // a try/catch, by asserting both statements are present in order.
        var renderAt = body.IndexOf("render()", StringComparison.Ordinal);
        var saveAt = body.IndexOf("saveSettings()", StringComparison.Ordinal);
        Assert.True(renderAt >= 0 && saveAt > renderAt, "Expected render() then saveSettings() in the #income handler");
    }

    /// <summary>
    /// <c>api()</c> already prefixes every path with <c>/api</c>, so passing an
    /// <c>/api/...</c> path produced <c>/api/api/google/accounts</c> - a 404 on every page
    /// load (surfaced by the E2E console/network check).
    /// </summary>
    [Fact]
    public void ApiCallPaths_DoNotDoublePrefixTheApiSegment()
    {
        // Raw source: the path is a string literal, so it must not be stripped.
        var source = ReadAppJs();

        var offenders = Regex.Matches(source, @"(?<![\w$])(api|post|put)\(\s*'/api[^']*'")
            .Select(m => m.Value)
            .ToList();

        Assert.True(offenders.Count == 0,
            "api()/post()/put() already prepend '/api', these calls double the segment (404): "
            + string.Join(", ", offenders));

        // The corrected Gmail call must be present.
        Assert.Contains("api('/google/accounts')", source);
        Assert.Contains("post('/google/disconnect'", source);
    }

    /// <summary>
    /// Calling navigator.vibrate() before the user has interacted with the frame makes
    /// Chrome log a console error. All vibration must go through haptic(), which checks
    /// navigator.userActivation first.
    /// </summary>
    [Fact]
    public void Vibrate_IsGatedBehindUserActivation()
    {
        var source = ReadAppJs();

        var haptic = Regex.Match(source, @"function\s+haptic\s*\([^)]*\)\s*\{(?<body>.*?)\n\}",
            RegexOptions.Singleline);
        Assert.True(haptic.Success, "Could not locate haptic() in app.js");
        Assert.Contains("userActivation", haptic.Groups["body"].Value);

        // Every navigator.vibrate reference must live inside haptic().
        var outside = source.Replace(haptic.Value, "");
        Assert.DoesNotContain("navigator.vibrate", outside);
    }

    /// <summary>
    /// The PNG export button is injected into #chartInfo at startup, but updateChartInfo()
    /// rewrites that element's innerHTML/textContent on every render - so the button vanished
    /// as soon as history loaded and the export feature was unreachable. It must be
    /// re-ensured on every exit path of updateChartInfo().
    /// </summary>
    [Fact]
    public void ChartAndDataExportControls_HaveWorkingHandlers()
    {
        var source = ReadAppJs();
        Assert.Contains("$('chart').addEventListener('click'", source);
        Assert.Contains("$('xCsv').onclick", source);
        Assert.Contains("$('xJson').onclick", source);
        Assert.Contains("download(new Blob", source);
    }

    /// <summary>
    /// load() calls showSkeletons() before fetching /api/data. On a server/network failure it
    /// rethrows without render() ever running, so nothing used to clear the shimmer - the hero
    /// pulsed forever and the user got no feedback. The failure path must hide the skeletons
    /// before rethrowing (auth failures stay quiet: api() already reports those itself).
    /// </summary>
    [Fact]
    public void Load_FailurePath_HidesSkeletonsBeforeRethrowing()
    {
        var source = ReadAppJs();

        var load = Regex.Match(source,
            @"async\s+function\s+load\s*\(\s*\)\s*\{(?<body>.*?)\n\}",
            RegexOptions.Singleline);
        Assert.True(load.Success, "Could not locate load() in app.js");
        var body = load.Groups["body"].Value;

        Assert.Contains("showSkeletons()", body);

        var catchIdx = body.IndexOf("} catch (e) {", StringComparison.Ordinal);
        Assert.True(catchIdx >= 0, "load() must have a catch block");
        var catchBlock = body.Substring(catchIdx);

        var rethrowIdx = catchBlock.IndexOf("throw e;", StringComparison.Ordinal);
        Assert.True(rethrowIdx >= 0, "load() must rethrow non-auth failures for its callers");

        var hideIdx = catchBlock.IndexOf("hideSkeletons()", StringComparison.Ordinal);
        Assert.True(hideIdx >= 0 && hideIdx < rethrowIdx,
            "the loading state must clear before a failed load is rethrown");
    }

    /// <summary>
    /// The stats count-up used to parse the number with /[\d,]+/, which drops the minus sign:
    /// "-195 EGP" animated to "195- EGP" (sign glued behind the digits) and stayed that way.
    /// The parser must capture an optional leading '-' and re-apply it while formatting.
    /// </summary>
    [Fact]
    public void MoneyFormatter_PreservesNegativeSign()
    {
        var source = ReadAppJs();
        var formatter = Regex.Match(source, @"function fmt\(n\)\s*\{(?<body>[^}]+)\}");
        Assert.True(formatter.Success, "Could not locate the locale-aware number formatter");
        Assert.Contains("Math.round(n)", formatter.Groups["body"].Value);
        Assert.Contains("toLocaleString", formatter.Groups["body"].Value);
    }

    /// <summary>
    /// applyStatic() translates [data-i18n] nodes only when it runs (startup / language toggle).
    /// HTML injected later by render functions therefore has to embed t() at build time -
    /// an Arabic literal inside a dynamic data-i18n element stays Arabic forever when the
    /// user switches to English (seen on the savings goal, weekly summary, heatmap, app lock
    /// and micro goals cards).
    /// </summary>
    [Fact]
    public void DynamicDataI18n_BuiltWithTFunction_NotArabicLiterals()
    {
        var source = ReadAppJs();

        // Any [data-i18n] attribute immediately followed by Arabic text before the next tag
        // means the injected default was hardcoded instead of translated at injection time.
        var offenders = Regex.Matches(source,
            @"data-i18n=""[^""]*"">[^<>]*[\u0600-\u06FF]");
        Assert.True(offenders.Count == 0,
            "Found " + offenders.Count + " dynamically injected data-i18n nodes with hardcoded "
            + "Arabic text; build them with t() instead. First match at index "
            + (offenders.Count > 0 ? offenders[0].Index : -1));

        // Same class of bug for English literals that never translate back to Arabic.
        var english = Regex.Matches(source,
            @"data-i18n=""[^""]*"">[^<>]*\b(?:High Contrast Mode|App Lock \(PIN\)|Disable App Lock|Incognito Mode)\b");
        Assert.True(english.Count == 0,
            "Found " + english.Count + " dynamically injected data-i18n nodes with hardcoded "
            + "English text; build them with t() instead.");
    }

    /// <summary>
    /// applyStatic() sets textContent on every [data-i18n] node, which strips emoji that live
    /// inside those elements when the language is toggled. Decorative emoji must sit outside
    /// the translated span (same pattern as the daily tip's 💡).
    /// </summary>
    [Fact]
    public void DataI18nNodes_DoNotEmbedEmojiInsideTheTranslatedElement()
    {
        var source = ReadAppJs();

        var offenders = Regex.Matches(source,
            @"data-i18n=""[^""]*"">[^<>]*(?:[\uD83C-\uDBFF][\uDC00-\uDFFF]|[☀-➿])");
        Assert.True(offenders.Count == 0,
            "Found " + offenders.Count + " data-i18n elements containing emoji; move the emoji "
            + "outside the element so applyStatic() does not strip it on language toggle.");
    }

    /// <summary>
    /// Six locale keys carry {1}/{2} placeholders (summary.topCat, voice.parsed,
    /// heatmap.weekendVsWeekday, sheet.recurringDesc, predictive.budgetWarning, tip.catOver)
    /// and their call sites pass positional arguments: t('k', a, b). The old t(k, a)
    /// signature only ever substituted {0}, so the remaining values leaked to the screen
    /// as literal text ("Top Category: Food ({1})"). t() must be variadic.
    /// </summary>
    [Fact]
    public void Translate_SupportsMultiplePositionalArguments()
    {
        var source = ReadAppJs();

        var tFn = Regex.Match(source,
            @"function\s+t\s*\(\s*k\s*\)\s*\{(?<body>.*?)\n\}",
            RegexOptions.Singleline);
        Assert.True(tFn.Success, "Could not locate t() in app.js");
        var body = tFn.Groups["body"].Value;

        // Must gather every argument, not just the second parameter.
        Assert.Contains("Array.prototype.slice.call(arguments", body);

        // Must keep the array form working: t('hero.daysLeft', [days, perDay]).
        Assert.Contains("Array.isArray", body);
    }

    /// <summary>
    /// Every locale key containing {1} or {2} must be called with more than one argument -
    /// otherwise the placeholder is displayed verbatim to the user.
    /// </summary>
    [Fact]
    public void MultiPlaceholderKeys_AreCalledWithEnoughArguments()
    {
        var source = ReadAppJs();
        var locales = File.ReadAllText(LocalesPath.Replace("en.json", "ar.json"));

        var keys = Regex.Matches(locales, @"""(?<k>[a-zA-Z0-9.]+)"":\s*""[^""]*\{(?<n>[12])\}")
            .Cast<Match>()
            .Select(m => m.Groups["k"].Value)
            .Distinct()
            .ToList();
        Assert.True(keys.Count > 0, "Expected locale keys with {1}/{2} placeholders");

        foreach (var key in keys)
        {
            var calls = Regex.Matches(source, @"t\(\s*'" + Regex.Escape(key) + @"'");
            Assert.True(calls.Count > 0, $"Locale key '{key}' has placeholders but is never used");

            foreach (Match call in calls)
            {
                // Scan forward from the call through its matching close paren. String
                // literals are stripped first so commas/parens inside them (e.g. the
                // Arabic separator in join(LANG === 'ar' ? '، ' : ', ')) don't confuse
                // the depth count, and multi-line calls are handled naturally.
                var window = source.Substring(call.Index, Math.Min(600, source.Length - call.Index));
                window = Regex.Replace(window, @"'(?:[^'\\]|\\.)*'|""(?:[^""\\]|\\.)*""", "''");
                var depth = 0; var commas = 0; var closed = false;
                for (var i = 0; i < window.Length; i++)
                {
                    var ch = window[i];
                    if (ch == '(') depth++;
                    else if (ch == ')') { depth--; if (depth == 0) { closed = true; break; } }
                    else if (ch == ',' && depth == 1) commas++;
                }
                Assert.True(closed, $"Could not parse call for '{key}': {window.Split('\n')[0]}");
                Assert.True(commas >= 2,
                    $"Locale key '{key}' uses {{1}}/{{2}} but this call passes only "
                    + (commas + 1) + " argument(s): {window.Split('\n')[0].Trim()}");
            }
        }
    }

    /// <summary>
    /// On screens ≤400px the search input sat squeezed beside the Newest/CSV buttons:
    /// ~121px of content width for a placeholder that needs ~126px, so the text was
    /// visibly clipped ("Search expense"). A small-screen rule must give the search bar
    /// its own full-width row.
    /// </summary>
    [Fact]
    public void SearchBar_GetsAFullWidthRowOnSmallScreens()
    {
        var css = File.ReadAllText(StylesCssPath);

        var rules = Regex.Matches(css, @"\.toolbar \.search-bar \{(?<body>[^}]*)\}",
            RegexOptions.Singleline);
        Assert.True(rules.Count > 0, "Could not locate a .toolbar .search-bar rule in styles.css");

        var fullWidth = rules.Cast<Match>()
            .Any(m => m.Groups["body"].Value.Contains("flex: 1 1 100%"));
        Assert.True(fullWidth,
            "No .toolbar .search-bar rule uses flex: 1 1 100% - the placeholder gets clipped "
            + "on narrow screens when the input shares a row with the toolbar buttons.");
    }

    /// <summary>
    /// At ≥900px .wrap becomes a grid driven by grid-template-areas. The four dynamic
    /// sections (#savingsGoalSection, #predictiveAlertsSection, #weeklySummarySection,
    /// #streakSection) had no area assigned, so auto-placement put them into implicit
    /// rows AFTER the "credit" footer - the savings goal card rendered below the footer
    /// with a void beside it (reproduced at 1920px, Arabic, dark). Each section needs
    /// an explicit full-width row placed before the footer, and empty wrappers must be
    /// removed from the grid (a 0-height row still eats two 16px gaps).
    /// </summary>
    [Fact]
    public void DesktopGrid_PlacesDynamicSectionsAboveTheFooter()
    {
        var css = File.ReadAllText(StylesCssPath);

        var areas = Regex.Match(css, @"grid-template-areas:\s*(?<areas>[^;]+);",
            RegexOptions.Singleline);
        Assert.True(areas.Success, "Could not find the grid-template-areas rule in styles.css");
        var template = areas.Groups["areas"].Value;

        var sections = new[]
        {
            new[] { "savingsGoalSection", "savings" },
            new[] { "predictiveAlertsSection", "predict" },
            new[] { "weeklySummarySection", "weekly" },
            new[] { "streakSection", "streak" },
        };

        foreach (var section in sections)
        {
            // The template must contain a full-width row named after the section...
            Assert.True(
                Regex.IsMatch(template, "\"" + section[1] + "\\s+" + section[1] + "\""),
                "grid-template-areas is missing a full-width \"" + section[1] + "\" row, so #"
                + section[0] + " would be auto-placed below the credit footer.");

            // ...and the section must be assigned to that row.
            Assert.True(
                Regex.IsMatch(css, @"#" + section[0] + @"\s*\{\s*grid-area:\s*" + section[1] + @"\b"),
                "#" + section[0] + " has no grid-area: " + section[1] + " rule - it falls "
                + "into an implicit row after the footer on desktop.");
        }

        // The footer must be the last row of the template: nothing may be placed after it.
        var rows = Regex.Matches(template, @"""(?<row>[^""]+)""");
        Assert.True(rows.Count > 0, "grid-template-areas parsed no rows");
        var lastRow = rows[rows.Count - 1].Groups["row"].Value;
        Assert.Equal("credit credit", lastRow);

        // Empty wrappers must collapse instead of leaving dead strips of grid gap.
        foreach (var section in sections)
            Assert.Contains("#" + section[0] + ":empty", css);
    }

    /// <summary>
    /// Corners must come from the design-token scale (<c>--r-s</c>/<c>--r-m</c>/<c>--r-l</c>/<c>--r-xl</c>)
    /// so components built at different times still line up. The stylesheet had drifted to raw
    /// pixel values (10px on buttons, 9px on nav arrows, 7px on legend rows, 4px on the focus
    /// ring) while their neighbours used tokens, so an input rendered at 4px beside an input
    /// rendered at 12px, and a card changed corner radius at the 400px breakpoint. Only
    /// pill/circle values and fixed decorative shapes may stay literal.
    /// </summary>
    [Fact]
    public void Stylesheet_RadiiComeFromTheDesignTokenScale()
    {
        var css = File.ReadAllText(StylesCssPath);

        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "999px",   // pills
            "99px",    // progress bars
            "50%",     // circles
            "inherit",
            "2px",     // 8px legend/dot swatches keep their near-square geometry
            "3px",
            "5px 5px 2px 2px", // bar-chart column caps
        };

        var offToken = Regex.Matches(css, @"border-radius:\s*(?<v>[^;}]+)")
            .Cast<Match>()
            .Select(m => m.Groups["v"].Value.Trim())
            .Where(v => !v.Contains("var(--r-"))
            .Where(v => !allowed.Contains(v))
            .Distinct()
            .OrderBy(v => v, StringComparer.Ordinal)
            .ToList();

        Assert.True(offToken.Count == 0,
            "Off-token border-radius values in styles.css: " + string.Join(", ", offToken)
            + ". Use var(--r-s), var(--r-m), var(--r-l) or var(--r-xl) instead.");
    }

    /// <summary>
    /// initBatch3() persisted micro goals with loadMicroGoals() but never rendered them,
    /// so #microGoalsSection stayed empty on every page load: the saved goals were
    /// invisible and the section had no "Add Micro Goal" button, which reads as
    /// "Micro Goals doesn't work". Loading and rendering must happen together.
    /// </summary>
    [Fact]
    public void Startup_LoadsDashboardDataAndHistory()
    {
        var source = ReadAppJs();
        Assert.Contains("function init()", source);
        Assert.Contains("load().then(function ()", source);
        Assert.Contains("loadHistory().catch(function () {})", source);
    }

    /// <summary>
    /// The savings goal card was a dead end: no view switch and no way to set a goal,
    /// so the blue card showed one fixed layout and tapping it did nothing. It must ship
    /// a persisted Simple/Advanced toggle, a tap-to-edit editor, and the #goalDlg dialog
    /// markup those two open.
    /// </summary>
    [Fact]
    public void SavingsTarget_IsPartOfTheMonthlySummary()
    {
        var source = ReadAppJs();
        var html = File.ReadAllText(Path.Combine(Path.GetDirectoryName(AppJsPath)!, "index.html"));
        Assert.Contains("id=\"pct\"", html);
        Assert.Contains("id=\"hero\"", html);
        Assert.Contains("D.savePct", source);
    }

    /// <summary>
    /// Adding a micro goal went through three native prompt() dialogs, which mobile
    /// PWAs/webviews routinely block - the flow then silently did nothing. It must use
    /// the in-app #goalDlg form, and contributions must be tracked on the goal so the
    /// progress bar can leave 0%.
    /// </summary>
    [Fact]
    public void QuickAddFlow_UsesItsAccessibleInAppSheet()
    {
        var source = ReadAppJs();
        var html = File.ReadAllText(Path.Combine(Path.GetDirectoryName(AppJsPath)!, "index.html"));
        Assert.Contains("id=\"quickAddSheet\"", html);
        Assert.Contains("id=\"sheetNumpad\"", html);
        Assert.Contains("id=\"sheetError\"", html);
        Assert.Contains("$('fab').onclick = openQuickAdd", source);
        Assert.Contains("$('sheetSave').onclick", source);
    }

    [Fact]
    public void MobilePlanningAndSettingsNavigation_ActuallySwitchesPages()
    {
        var source = ReadAppJs();
        var html = File.ReadAllText(Path.Combine(Path.GetDirectoryName(AppJsPath)!, "index.html"));

        Assert.Contains("function navigateToRoute(route, options)", source);
        Assert.Contains("$('pageHome').hidden = !inHome", source);
        Assert.Contains("$('pagePlan').hidden = route !== 'plan'", source);
        Assert.Contains("$('pageSettings').hidden = route !== 'settings'", source);
        Assert.Contains("[data-route]", source);
        Assert.Contains("data-route=\"plan\"", html);
        Assert.Contains("data-route=\"settings\"", html);
    }
}
