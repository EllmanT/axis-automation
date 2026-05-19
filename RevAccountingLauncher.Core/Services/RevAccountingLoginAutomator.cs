using System.Diagnostics;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;

namespace RevAccountingLauncher.Services;

/// <summary>
/// Fills login fields via UI Automation (FlaUI UIA3).
/// </summary>
public sealed class RevAccountingLoginAutomator : IDisposable
{
    private readonly RevAccountingOptions _options;
    private UIA3Automation? _automation;

    public RevAccountingLoginAutomator(RevAccountingOptions options)
    {
        _options = options;
    }

    public void Dispose()
    {
        _automation?.Dispose();
        _automation = null;
    }

    /// <summary>
    /// Attempts to find email/password controls and submit. Writes progress to the console.
    /// </summary>
    public bool TryLogin(Process process)
    {
        _automation ??= new UIA3Automation();
        var automation = _automation;

        Console.WriteLine($"Waiting for revAccounting window (PID {process.Id})…");
        Application app;
        try
        {
            app = Application.Attach(process.Id);
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 5)
        {
            Console.WriteLine(
                "Access denied attaching to revAccounting (PID {0}). The app may be running elevated while this launcher is not. " +
                "Run this launcher as Administrator, or set LaunchElevated to false in appsettings.",
                process.Id);
            return false;
        }

        using var appDisposable = app;

        var rootWindow = WaitForLoginSurface(automation, appDisposable, TimeSpan.FromSeconds(_options.StartupTimeoutSeconds));
        if (rootWindow == null)
        {
            Console.WriteLine("Could not find a suitable top-level window for login.");
            return false;
        }

        Console.WriteLine($"Using window: \"{rootWindow.Title}\"");
        TrySideBySideLayout(rootWindow);
        BringWindowForward(rootWindow);
        UiPause("window ready — waiting before locating fields…");

        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(_options.LoginTimeoutSeconds);
        AutomationElement? emailBox = null;
        AutomationElement? passwordBox = null;

        while (DateTime.UtcNow < deadline && (emailBox == null || passwordBox == null))
        {
            TryResolveFields(rootWindow, ref emailBox, ref passwordBox);
            if (emailBox != null && passwordBox != null)
                break;
            Thread.Sleep(250);
        }

        if (emailBox == null || passwordBox == null)
        {
            Console.WriteLine(
                "Could not locate email/password fields. Use Inspect / Accessibility Insights and set " +
                "EmailFieldAutomationId / PasswordFieldAutomationId (or Name) in configuration.");
            TryKeyboardTabFallback(rootWindow);
            return false;
        }

        Console.WriteLine(
            $"Found email field (AutomationId=\"{DescribeField(emailBox)}\") and password field (AutomationId=\"{DescribeField(passwordBox)}\").");

        BringWindowForward(rootWindow);
        UiPause("about to type email…");
        Console.WriteLine("Entering email…");
        SetFieldText(emailBox, _options.Email);

        BringWindowForward(rootWindow);
        UiPause("about to type password…");
        Console.WriteLine("Entering password…");
        SetFieldText(passwordBox, _options.Password);

        BringWindowForward(rootWindow);
        UiPause("about to submit login…");
        if (!TryClickLoginButton(rootWindow))
        {
            Console.WriteLine("Login button not found; sending Enter.");
            passwordBox.Focus();
            Keyboard.Type(VirtualKeyShort.ENTER);
        }
        else
        {
            Console.WriteLine("Clicked Login button.");
        }

        Console.WriteLine("Login automation finished.");
        return true;
    }

    private void TrySideBySideLayout(Window rootWindow)
    {
        if (!_options.ArrangeSideBySide || _options.ConsoleWindowHandle == IntPtr.Zero)
            return;

        try
        {
            var appHwnd = rootWindow.Properties.NativeWindowHandle.ValueOrDefault;
            SideBySideWindowHelper.ArrangeConsoleLeftAppRight(_options.ConsoleWindowHandle, appHwnd);
            Console.WriteLine("Arranged console (left) and revAccounting (right) side by side.");
        }
        catch
        {
            // Best-effort layout only.
        }
    }

    private Window? WaitForLoginSurface(AutomationBase automation, Application app, TimeSpan timeout)
    {
        Window? window = null;
        Retry.WhileFalse(
            () =>
            {
                window = PickLoginWindow(automation, app);
                return window != null && window.IsAvailable;
            },
            timeout,
            TimeSpan.FromMilliseconds(300));

        return window != null && window.IsAvailable ? window : null;
    }

    private Window? PickLoginWindow(AutomationBase automation, Application app)
    {
        var windows = app.GetAllTopLevelWindows(automation).Where(w => w.IsAvailable).ToList();
        if (windows.Count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(_options.LoginWindowTitleContains))
        {
            var needle = _options.LoginWindowTitleContains;
            var match = windows.FirstOrDefault(w =>
                w.Title.Contains(needle, StringComparison.OrdinalIgnoreCase));
            if (match != null)
                return match;
        }

        foreach (var w in OrderWindows(windows))
        {
            if (FindEditableFields(w).Count >= 2)
                return w;
        }

        try
        {
            var main = app.GetMainWindow(automation, TimeSpan.FromMilliseconds(200));
            if (main != null && main.IsAvailable)
                return main;
        }
        catch
        {
            // ignored
        }

        return OrderWindows(windows).FirstOrDefault();
    }

    private static IEnumerable<Window> OrderWindows(List<Window> windows)
    {
        return windows
            .OrderByDescending(w => w.Properties.NativeWindowHandle.ValueOrDefault != IntPtr.Zero)
            .ThenByDescending(w => string.IsNullOrEmpty(w.Title) ? 0 : 1);
    }

    private void TryResolveFields(Window root, ref AutomationElement? emailBox, ref AutomationElement? passwordBox)
    {
        if (!string.IsNullOrWhiteSpace(_options.EmailFieldAutomationId))
            emailBox ??= FindInputField(root, _options.EmailFieldAutomationId);

        if (!string.IsNullOrWhiteSpace(_options.PasswordFieldAutomationId))
            passwordBox ??= FindInputField(root, _options.PasswordFieldAutomationId);

        if (!string.IsNullOrWhiteSpace(_options.EmailFieldName))
            emailBox ??= ResolveEditableTarget(root.FindFirstDescendant(cf => cf.ByName(_options.EmailFieldName)));

        if (!string.IsNullOrWhiteSpace(_options.PasswordFieldName))
            passwordBox ??= ResolveEditableTarget(root.FindFirstDescendant(cf => cf.ByName(_options.PasswordFieldName)));

        if (emailBox != null && passwordBox != null)
            return;

        var fields = FindEditableFields(root);
        var passwordCandidates = fields.Where(LooksLikePasswordField).ToList();
        var nonPassword = fields.Where(f => !LooksLikePasswordField(f)).ToList();

        if (emailBox == null && nonPassword.Count > 0)
            emailBox = nonPassword[0];

        if (passwordBox == null)
        {
            if (passwordCandidates.Count > 0)
                passwordBox = passwordCandidates[0];
            else if (nonPassword.Count > 1)
                passwordBox = nonPassword[1];
        }

        if (emailBox != null && passwordBox != null && ReferenceEquals(emailBox, passwordBox))
        {
            var email = emailBox;
            passwordBox = fields.FirstOrDefault(f => !ReferenceEquals(f, email));
        }
    }

    private static AutomationElement? FindInputField(AutomationElement root, string automationId) =>
        ResolveEditableTarget(root.FindFirstDescendant(cf => cf.ByAutomationId(automationId)));

    private static AutomationElement? ResolveEditableTarget(AutomationElement? element)
    {
        if (element == null)
            return null;

        if (element.ControlType == ControlType.Edit)
            return element;

        var innerEdit = element.FindFirstDescendant(cf => cf.ByControlType(ControlType.Edit));
        return innerEdit ?? element;
    }

    private static string DescribeField(AutomationElement element)
    {
        try
        {
            var id = element.AutomationId;
            if (!string.IsNullOrWhiteSpace(id))
                return id;

            var parentId = element.Parent?.AutomationId;
            if (!string.IsNullOrWhiteSpace(parentId))
                return parentId!;
        }
        catch
        {
            // ignored
        }

        return element.ControlType.ToString();
    }

    private static List<AutomationElement> FindEditableFields(AutomationElement root)
    {
        var edits = root.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit)).ToList();
        var docs = root.FindAllDescendants(cf => cf.ByControlType(ControlType.Document)).ToList();

        var combined = new List<AutomationElement>();
        combined.AddRange(edits);
        foreach (var d in docs)
        {
            if (combined.All(x => !ReferenceEquals(x, d)))
                combined.Add(d);
        }

        return combined
            .Select(ResolveEditableTarget)
            .Where(e => e != null)
            .Cast<AutomationElement>()
            .Where(e => e.Properties.IsEnabled.ValueOrDefault)
            .Where(e => !e.Properties.IsOffscreen.ValueOrDefault)
            .ToList();
    }

    private static bool LooksLikePasswordField(AutomationElement element)
    {
        try
        {
            if (element.Properties.IsPassword.ValueOrDefault)
                return true;

            var name = element.Name ?? "";
            var id = element.AutomationId ?? "";
            var parentId = element.Parent?.AutomationId ?? "";
            if (name.Contains("password", StringComparison.OrdinalIgnoreCase))
                return true;
            if (id.Contains("password", StringComparison.OrdinalIgnoreCase))
                return true;
            if (parentId.Contains("password", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        catch
        {
            // ignored
        }

        return false;
    }

    private static void SetFieldText(AutomationElement element, string text)
    {
        element = ResolveEditableTarget(element) ?? element;
        BringFieldIntoView(element);
        element.Click();
        Thread.Sleep(100);
        element.Focus();

        try
        {
            var tb = element.AsTextBox();
            tb.Text = text;
            if (string.Equals(tb.Text, text, StringComparison.Ordinal))
                return;
        }
        catch
        {
            // Fall through to keyboard input (Siticone/WinForms often need keystrokes).
        }

        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        Keyboard.Type(VirtualKeyShort.DELETE);
        Keyboard.Type(text);
    }

    private static void BringFieldIntoView(AutomationElement element)
    {
        try
        {
            element.Patterns.ScrollItem.Pattern.ScrollIntoView();
        }
        catch
        {
            // ignored
        }
    }

    private bool TryClickLoginButton(AutomationElement root)
    {
        if (!string.IsNullOrWhiteSpace(_options.LoginButtonAutomationId))
        {
            var configured = root.FindFirstDescendant(cf => cf.ByAutomationId(_options.LoginButtonAutomationId));
            if (configured != null && TryInvokeOrClick(configured))
                return true;
        }

        var buttons = root.FindAllDescendants(cf => cf.ByControlType(ControlType.Button)).ToList();
        foreach (var btn in buttons)
        {
            if (MatchesLoginLabel(btn.Name) && TryInvokeOrClick(btn))
                return true;
        }

        foreach (var candidate in root.FindAllDescendants())
        {
            if (candidate.ControlType == ControlType.Button)
                continue;

            if (candidate.ControlType == ControlType.Text)
                continue;

            var name = candidate.Name ?? "";
            var id = candidate.AutomationId ?? "";
            if (string.Equals(id, "ButtonLogin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "LOGIN", StringComparison.OrdinalIgnoreCase))
            {
                if (TryInvokeOrClick(candidate))
                    return true;
            }
        }

        return false;
    }

    private static bool MatchesLoginLabel(string? name) =>
        !string.IsNullOrWhiteSpace(name)
        && (name.Contains("Login", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Sign in", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Log in", StringComparison.OrdinalIgnoreCase));

    private static bool TryInvokeOrClick(AutomationElement element)
    {
        try
        {
            if (element.Patterns.Invoke.IsSupported)
            {
                element.Patterns.Invoke.Pattern.Invoke();
                return true;
            }
        }
        catch
        {
            // ignored
        }

        try
        {
            element.AsButton()?.Invoke();
            return true;
        }
        catch
        {
            // ignored
        }

        try
        {
            element.Click();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void UiPause(string reason)
    {
        var ms = _options.PauseBetweenUiStepsMilliseconds;
        if (ms <= 0)
            return;

        Console.WriteLine($"Pausing {ms} ms ({reason})");
        Thread.Sleep(ms);
    }

    private static void BringWindowForward(Window window)
    {
        try
        {
            var hwnd = window.Properties.NativeWindowHandle.ValueOrDefault;
            WindowForegroundHelper.BringToFront(hwnd);
            window.Focus();
        }
        catch
        {
            // Best-effort only.
        }
    }

    private void TryKeyboardTabFallback(AutomationElement root)
    {
        Console.WriteLine("Attempting brittle Tab-key fallback (may not reach the correct fields)…");
        if (root is Window w)
            BringWindowForward(w);
        root.Focus();
        for (var i = 0; i < 12; i++)
            Keyboard.Type(VirtualKeyShort.TAB);

        Keyboard.Type(_options.Email);
        Keyboard.Type(VirtualKeyShort.TAB);
        Keyboard.Type(_options.Password);
        Keyboard.Type(VirtualKeyShort.ENTER);
    }
}
