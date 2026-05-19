using System.Runtime.InteropServices;

using System.Security.Principal;

using System.Text;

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



var consoleHwnd = GetConsoleWindow();

options.ConsoleWindowHandle = consoleHwnd;



if (string.IsNullOrWhiteSpace(options.ExecutablePath))

{

    Console.WriteLine(

        "RevAccounting:ExecutablePath is empty. Set it in appsettings.json next to this executable.");

    return 1;

}



if (options.ArrangeSideBySide && consoleHwnd != IntPtr.Zero)

{

    SideBySideWindowHelper.PositionConsoleLeftHalf(consoleHwnd);

    Console.WriteLine("Console moved to the left half — revAccounting will open on the right.");

}



Console.WriteLine();

Console.WriteLine("=== RevAccounting interactive launcher ===");

Console.WriteLine("Enter your login (press Enter on email/password to use defaults from appsettings if set).");

Console.WriteLine();



var email = PromptEmail(options.Email);

var password = PromptPassword(options.Password);



if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))

{

    Console.WriteLine("Email and password are required.");

    return 1;

}



options.Email = email.Trim();

options.Password = password;



if (!IsProcessElevated())

{

    Console.WriteLine();

    Console.WriteLine(

        "Warning: This launcher is not elevated. Automating an elevated revAccounting window usually fails. " +

        "Run Visual Studio or your terminal as Administrator if nothing types into the app.");

}



Console.WriteLine();

try

{

    if (options.LaunchElevated && !IsProcessElevated())
    {
        Console.WriteLine(
            "LaunchElevated is true but this launcher is not running as Administrator. " +
            "Starting revAccounting without UAC so login automation can attach. " +
            "To use UAC, run this console as Administrator.");
    }
    else
    {
        Console.WriteLine(
            options.LaunchElevated
                ? "Launching revAccounting as Administrator (approve UAC when prompted)…"
                : "Launching revAccounting without UAC (LaunchElevated=false)…");
    }

    var launcher = new RevAccountingProcessLauncher();

    using var process = launcher.Launch(

        options.ExecutablePath,

        TimeSpan.FromSeconds(Math.Max(5, options.StartupTimeoutSeconds)),

        options.LaunchElevated);



    Console.WriteLine($"Detected process Id={process.Id}.");

    Console.WriteLine("Watch the revAccounting window on the right — automation runs step by step.");

    Thread.Sleep(Math.Max(0, options.PauseBetweenUiStepsMilliseconds));



    using var login = new RevAccountingLoginAutomator(options);

    var ok = login.TryLogin(process);

    Console.WriteLine(ok ? "Done." : "Completed with errors — see messages above.");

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



static string PromptEmail(string configDefault)

{

    var hint = string.IsNullOrWhiteSpace(configDefault) ? "" : $" [default: {configDefault}]";

    Console.Write($"Email{hint}: ");

    var line = Console.ReadLine()?.Trim() ?? "";

    return string.IsNullOrEmpty(line) ? configDefault.Trim() : line;

}



static string PromptPassword(string configDefault)

{

    var hasDefault = !string.IsNullOrWhiteSpace(configDefault);

    Console.Write(hasDefault ? "Password [Enter for default]: " : "Password: ");

    var typed = ReadPasswordMasked();

    return string.IsNullOrEmpty(typed) ? configDefault : typed;

}



static string ReadPasswordMasked()

{

    var sb = new StringBuilder();

    while (true)

    {

        var key = Console.ReadKey(intercept: true);

        if (key.Key == ConsoleKey.Enter)

        {

            Console.WriteLine();

            break;

        }



        if (key.Key == ConsoleKey.Backspace)

        {

            if (sb.Length > 0)

            {

                sb.Length--;

                Console.Write("\b \b");

            }



            continue;

        }



        if (key.KeyChar is not '\0' && !char.IsControl(key.KeyChar))

        {

            sb.Append(key.KeyChar);

            Console.Write('*');

        }

    }



    return sb.ToString();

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

