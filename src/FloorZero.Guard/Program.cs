using System.Text;
using FloorZero.Guard;

// Claude Code blocks the call on exit 2
try
{
    var answer = await HostClient.AskAsync().WaitAsync(HostClient.Limit);
    HookOutput.Write(answer);
    return 0;
}
catch (Exception exception)
{
    using var error = Console.OpenStandardError();
    error.Write(Encoding.UTF8.GetBytes(Refusal.Describe(exception)));
    return 2;
}
