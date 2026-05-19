namespace RevAccountingLauncher;

/// <summary>
/// Bound from configuration section "RevAccounting".
/// </summary>
public sealed class RevAccountingOptions
{
    public const string SectionName = "RevAccounting";

    /// <summary>Full path to the revAccounting executable.</summary>
    public string ExecutablePath { get; set; } = "";

    public string Email { get; set; } = "";

    public string Password { get; set; } = "";

    /// <summary>How long to wait for the process and a main window after launch.</summary>
    public int StartupTimeoutSeconds { get; set; } = 60;

    /// <summary>How long to search for login fields after a window is visible.</summary>
    public int LoginTimeoutSeconds { get; set; } = 30;

    /// <summary>Optional UIA AutomationId for the email field (from Inspect / Accessibility Insights).</summary>
    public string? EmailFieldAutomationId { get; set; }

    /// <summary>Optional UIA AutomationId for the password field.</summary>
    public string? PasswordFieldAutomationId { get; set; }

    /// <summary>Optional UIA Name for the email field.</summary>
    public string? EmailFieldName { get; set; }

    /// <summary>Optional UIA Name for the password field.</summary>
    public string? PasswordFieldName { get; set; }

    /// <summary>Optional UIA AutomationId for the login/submit control.</summary>
    public string? LoginButtonAutomationId { get; set; }

    /// <summary>Optional substring matched against top-level window titles (helps when login is not the "main" window).</summary>
    public string? LoginWindowTitleContains { get; set; }

    /// <summary>
    /// Pause after launch and between UI steps (ms) so the revAccounting window stays visible while automation runs. Use 0 to minimize delays.
    /// </summary>
    public int PauseBetweenUiStepsMilliseconds { get; set; } = 1000;

    /// <summary>
    /// When true, resize/move the console to the left half and revAccounting to the right half of the monitor nearest the console (requires <see cref="ConsoleWindowHandle"/>).
    /// </summary>
    public bool ArrangeSideBySide { get; set; } = true;

    /// <summary>
    /// Native HWND of the console window (e.g. from <c>GetConsoleWindow()</c>). Used when <see cref="ArrangeSideBySide"/> is true.
    /// </summary>
    public IntPtr ConsoleWindowHandle { get; set; } = IntPtr.Zero;

    /// <summary>
    /// When true (default), starts the app via UAC (runas). Set false if the app must not be elevated or you want to avoid UAC during testing.
    /// </summary>
    public bool LaunchElevated { get; set; } = true;
}
