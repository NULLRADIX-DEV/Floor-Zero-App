using System.Diagnostics;
using System.Text;
using System.Text.Json;

const string ChildFlag = "--sleep-child";
const string WriterFlag = "--write-child";
const string BurnFlag = "--burn";
const int InputClosed = 3;
var childLifetime = TimeSpan.FromSeconds(60);

if (args.Length == 1 && args[0] == ChildFlag)
{
    Thread.Sleep(childLifetime);
    return 0;
}

if (args.Length == 1 && args[0] == BurnFlag)
{
    var burning = Stopwatch.StartNew();
    while (burning.Elapsed < childLifetime)
    {
    }

    return 0;
}

if (args.Length == 1 && args[0] == WriterFlag)
{
    var stdout = Console.OpenStandardOutput();
    for (var count = 0; count < 600; count++)
    {
        stdout.Write("{\"type\":\"noise\"}\n"u8);
        stdout.Flush();
        Thread.Sleep(100);
    }

    return 0;
}

// A real host asks for the version before it starts a session
if (args is ["--version"] && Environment.GetEnvironmentVariable("FAKE_CLAUDE_VERSION") is { } version)
{
    Console.WriteLine(version);
    return 0;
}

var logPath = Environment.GetEnvironmentVariable("FAKE_CLAUDE_LOG");
var scriptPath = Environment.GetEnvironmentVariable("FAKE_CLAUDE_SCRIPT");
var utf8 = new UTF8Encoding(false);
using var input = new StreamReader(Console.OpenStandardInput(), utf8);
using var output = new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true, NewLine = "\n" };

Log(new
{
    kind = "start",
    pid = Environment.ProcessId,
    args,
    env = new[] { "CLAUDE_CONFIG_DIR", "CLAUDE_CODE_DISABLE_AUTO_MEMORY", "DISABLE_AUTOUPDATER", "FLOORZERO_HOME", "MSBUILDDISABLENODEREUSE", "UseSharedCompilation" }
        .ToDictionary(name => name, Environment.GetEnvironmentVariable),
    envNames = Environment.GetEnvironmentVariables().Keys.Cast<string>().Order().ToArray(),
    hasApiKey = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")),
});

if (scriptPath is null)
{
    return 0;
}

string? held = null;

foreach (var instruction in File.ReadAllLines(scriptPath).Where(line => !string.IsNullOrWhiteSpace(line)))
{
    using var document = JsonDocument.Parse(instruction);
    var step = document.RootElement;

    if (step.TryGetProperty("emit", out var emit))
    {
        output.WriteLine(emit.GetRawText());
    }
    else if (step.TryGetProperty("raw", out var raw))
    {
        output.Write(raw.GetString());
    }
    else if (step.TryGetProperty("waitInput", out _))
    {
        if (ReadInputLine() is null)
        {
            return InputClosed;
        }
    }
    else if (step.TryGetProperty("acceptInput", out _))
    {
        if (ReadInputLine() is not { } line)
        {
            return InputClosed;
        }

        output.WriteLine(AcceptedReplay(line));
    }
    else if (step.TryGetProperty("holdInput", out _))
    {
        held = ReadInputLine();
        if (held is null)
        {
            return InputClosed;
        }
    }
    else if (step.TryGetProperty("acceptHeld", out _))
    {
        // The text before it goes out in the same write, so both reach the reader together
        var before = step.TryGetProperty("before", out var text) ? text.GetString() : null;
        output.Write(before + AcceptedReplay(held ?? throw new InvalidOperationException("Nothing held")) + "\n");
    }
    else if (step.TryGetProperty("queueHeld", out _))
    {
        output.WriteLine(Queued(held ?? throw new InvalidOperationException("Nothing held")));
    }
    else if (step.TryGetProperty("waitInterrupt", out _))
    {
        if (ReadUntilInterrupt() is null)
        {
            return InputClosed;
        }
    }
    else if (step.TryGetProperty("answerInterrupt", out _))
    {
        if (ReadUntilInterrupt() is not { } interrupt)
        {
            return InputClosed;
        }

        output.WriteLine(InterruptAnswer(interrupt));
    }
    else if (step.TryGetProperty("hook", out var hook))
    {
        RunHook(hook);
    }
    else if (step.TryGetProperty("writeFile", out var file))
    {
        var path = Path.GetFullPath(file.GetString()!);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, step.TryGetProperty("content", out var content) ? content.GetString() : "x");
    }
    else if (step.TryGetProperty("mark", out _))
    {
        Log(new { kind = "mark" });
    }
    else if (step.TryGetProperty("stderr", out var error))
    {
        Console.Error.WriteLine(error.GetString());
    }
    else if (step.TryGetProperty("sleepMs", out var sleep))
    {
        Thread.Sleep(sleep.GetInt32());
    }
    else if (step.TryGetProperty("spawnChild", out _))
    {
        SpawnChild();
    }
    else if (step.TryGetProperty("spawnWriter", out _))
    {
        SpawnInheriting(WriterFlag);
    }
    else if (step.TryGetProperty("spawnHolder", out _))
    {
        SpawnInheriting(ChildFlag);
    }
    else if (step.TryGetProperty("exit", out var exit))
    {
        return exit.GetInt32();
    }
    else
    {
        Console.Error.WriteLine($"Unknown instruction: {instruction}");
        return 2;
    }
}

return 0;

string? ReadInputLine()
{
    var line = input.ReadLine();
    if (line is not null)
    {
        Log(new { kind = "input", line });
    }

    return line;
}

string? ReadUntilInterrupt()
{
    string? line;
    while ((line = ReadInputLine()) is not null && !IsInterrupt(line))
    {
    }

    return line;
}

static string InterruptAnswer(string interrupt)
{
    using var request = JsonDocument.Parse(interrupt);
    return JsonSerializer.Serialize(new
    {
        type = "control_response",
        response = new { subtype = "success", request_id = request.RootElement.GetProperty("request_id").GetString() },
    });
}

static bool IsInterrupt(string line) => line.Contains("\"subtype\":\"interrupt\"", StringComparison.Ordinal);

static string Queued(string line)
{
    using var message = JsonDocument.Parse(line);
    return JsonSerializer.Serialize(new { type = "command_lifecycle", command_uuid = message.RootElement.GetProperty("uuid").GetString(), state = "queued" });
}

static string AcceptedReplay(string line)
{
    using var message = JsonDocument.Parse(line);
    return JsonSerializer.Serialize(new
    {
        type = "user",
        uuid = message.RootElement.GetProperty("uuid").GetString(),
        session_id = "fake",
        isReplay = true,
        message = new { role = "user", content = "accepted" },
    });
}

void SpawnChild()
{
    // Windows children inherit the parent's pipes unless started through the shell
    var info = new ProcessStartInfo(Environment.ProcessPath!, ChildFlag);
    if (OperatingSystem.IsWindows())
    {
        info.UseShellExecute = true;
        info.WindowStyle = ProcessWindowStyle.Hidden;
    }
    else
    {
        info.UseShellExecute = false;
        info.RedirectStandardInput = info.RedirectStandardOutput = info.RedirectStandardError = true;
    }

    Log(new { kind = "child", pid = Process.Start(info)!.Id });
}

void SpawnInheriting(string flag)
{
    // Not redirected, so the child inherits the pipes and keeps them open
    var info = new ProcessStartInfo(Environment.ProcessPath!, flag) { UseShellExecute = false };
    Log(new { kind = "child", pid = Process.Start(info)!.Id });
}

// Starts the hook of the --settings argument like Claude does
void RunHook(JsonElement hook)
{
    using var settings = JsonDocument.Parse(args[Array.IndexOf(args, "--settings") + 1]);
    var stage = hook.GetProperty("hook_event_name").GetString()!;
    var command = settings.RootElement.GetProperty("hooks").GetProperty(stage)[0].GetProperty("hooks")[0].GetProperty("command").GetString()!;
    var info = new ProcessStartInfo(command.Trim('"'))
    {
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        StandardInputEncoding = utf8,
        StandardOutputEncoding = utf8,
        StandardErrorEncoding = utf8,
    };
    var request = hook.EnumerateObject().ToDictionary(property => property.Name, property => property.Value);
    request["cwd"] = JsonSerializer.SerializeToElement(Environment.CurrentDirectory);
    using var process = Process.Start(info)!;
    var answer = process.StandardOutput.ReadToEndAsync();
    var error = process.StandardError.ReadToEndAsync();
    process.StandardInput.Write(JsonSerializer.Serialize(request));
    process.StandardInput.Close();
    process.WaitForExit();
    Log(new { kind = "hook", exit = process.ExitCode, output = answer.Result, error = error.Result });
}

void Log(object entry)
{
    if (logPath is not null)
    {
        using var turn = LockLog(logPath + ".lock");
        using var stream = new FileStream(logPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        stream.Write(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(entry) + "\n"));
    }
}

// Appending is not atomic between processes, so they take turns
static FileStream LockLog(string path)
{
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            return new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        }
        catch (IOException) when (attempt < 2000)
        {
            Thread.Sleep(5);
        }
    }
}
