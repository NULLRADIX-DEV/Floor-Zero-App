using FloorZero.ClaudeExperiments;

switch (args)
{
    case ["hook", var decision, var logFolder]:
        return await HookStub.RunAsync(decision, logFolder);
    case ["sanitize", var source, var target, var wordFile]:
        return Recordings.Sanitize(source, target, wordFile);
    case ["check", var folder, var wordFile]:
        return Recordings.Check(folder, wordFile);
}

var experiments = StreamExperiments.All.ToDictionary(experiment => experiment.Name);

if (args.Length == 0 || args.Any(name => !experiments.ContainsKey(name)))
{
    Console.Error.WriteLine($"usage: <name>... with {string.Join(", ", experiments.Keys)}");
    Console.Error.WriteLine("       sanitize <source> <target> <file with private words>");
    Console.Error.WriteLine("       check <folder> <file with private words>");
    return 1;
}

foreach (var name in args)
{
    var workspace = await Workspace.CreateAsync(name);
    Console.WriteLine($"{name}: {workspace.Logs}");
    await experiments[name].RunAsync(workspace);
}

return 0;
