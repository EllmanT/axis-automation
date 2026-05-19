using System.Runtime.InteropServices;

using System.Security.Principal;

using Microsoft.Extensions.Configuration;

using RevAccountingLauncher;

using RevAccountingLauncher.Services;



var basePath = AppContext.BaseDirectory;

var configuration = new ConfigurationBuilder()

    .SetBasePath(basePath)

    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)

    .AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: false)

    .Build();



var options = new RevAccountingOptions();

configuration.GetSection(RevAccountingOptions.SectionName).Bind(options);



options.ConsoleWindowHandle = GetConsoleWindow();

if (options.ArrangeSideBySide && options.ConsoleWindowHandle != IntPtr.Zero)

{

    SideBySideWindowHelper.PositionConsoleLeftHalf(options.ConsoleWindowHandle);

    Console.WriteLine("Console moved to the left half — revAccounting will tile on the right when it opens.");

}



if (string.IsNullOrWhiteSpace(options.ExecutablePath))

{

    Console.WriteLine(

        "RevAccounting:ExecutablePath is empty. Set it in appsettings.json or appsettings.local.json.");

    return 1;

}



if (string.IsNullOrWhiteSpace(options.Email) || string.IsNullOrWhiteSpace(options.Password))

{

    Console.WriteLine(

        "Email or Password is empty in configuration. Set RevAccounting:Email and RevAccounting:Password " +

        "in appsettings.json, or override them in appsettings.local.json.\n" +

        "Note: EmailFieldName / PasswordFieldName are UI Automation control labels (from Inspect), not your login email/password.");

    return 1;

}



if (!IsProcessElevated())

{

    Console.WriteLine(

        "Warning: This process is not elevated. UI Automation often cannot drive windows of an " +

        "elevated (Administrator) app. If fields are not filled, run this console app as Administrator too.");

}



try

{

    if (options.LaunchElevated && !IsProcessElevated())
    {
        Console.WriteLine(
            "LaunchElevated is true but this launcher is not running as Administrator. " +
            "Starting revAccounting without UAC so login automation can attach to the process. " +
            "To use UAC, run this console as Administrator.");
    }
    else
    {
        Console.WriteLine(
            options.LaunchElevated
                ? "Launching revAccounting as Administrator (expect a UAC prompt)…"
                : "Launching revAccounting without UAC (LaunchElevated=false)…");
    }

    var launcher = new RevAccountingProcessLauncher();

    using var process = launcher.Launch(

        options.ExecutablePath,

        TimeSpan.FromSeconds(Math.Max(5, options.StartupTimeoutSeconds)),

        options.LaunchElevated);



    Console.WriteLine($"Detected process Id={process.Id}.");

    Console.WriteLine(

        "Pausing briefly so the revAccounting window can appear; watch that window for the next steps…");

    Thread.Sleep(Math.Max(0, options.PauseBetweenUiStepsMilliseconds));

    using var login = new RevAccountingLoginAutomator(options);

    var ok = login.TryLogin(process);

    return ok ? 0 : 1;

}

catch (FileNotFoundException ex)

{

    Console.WriteLine(ex.Message);

    return 1;

}

catch (InvalidOperationException ex)

{

    Console.WriteLine(ex.Message);

    return 1;

}

catch (TimeoutException ex)

{

    Console.WriteLine(ex.Message);

    return 1;

}

catch (Exception ex)

{

    Console.WriteLine($"Unexpected error: {ex}");

    return 1;

}



[DllImport("kernel32.dll")]

static extern IntPtr GetConsoleWindow();



static bool IsProcessElevated()

{

    try

    {

        using var identity = WindowsIdentity.GetCurrent();

        var principal = new WindowsPrincipal(identity);

        return principal.IsInRole(WindowsBuiltInRole.Administrator);

    }

    catch

    {

        return false;

    }

}

